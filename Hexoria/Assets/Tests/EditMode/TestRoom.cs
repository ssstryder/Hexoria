using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>A room whose connections are queues in memory. Messages travel as real bytes.</summary>
    internal sealed class TestRoom : IRoomLink, IRoomContent
    {
        public sealed class Copy
        {
            public ulong Connection;
            public RoomClient Client;
            public bool Open = true;
            public MatchState State;
            public readonly List<byte[]> Received = new List<byte[]>();
            public readonly List<MatchEvent> Events = new List<MatchEvent>();
            public readonly List<Refusal> Refusals = new List<Refusal>();
            public RejectReason? Rejected;
            public int Starts, Answers;
        }

        private readonly Dictionary<ulong, Copy> _copies = new Dictionary<ulong, Copy>();
        private readonly Queue<(ulong to, byte[] message)> _mail = new Queue<(ulong, byte[])>();
        private ulong _next = 1;
        public RoomHost Host;
        public byte[] Save;
        public ulong Version = 1;
        public ulong Seed = 11;

        public TestRoom() => Use(new RoomHost(this, this, 5, Dice));

        public IRandomSource Dice() => new SeededRandomSource(Seed);

        public void Use(RoomHost host)
        {
            Host = host;
            host.SaveChanged += save => Save = save;
        }

        // Boards of the test size serve any number of players.
        BoardState IRoomContent.Board(int players, uint seed) => MapGenerator.Generate(TestMaps.Settings(), seed).Board;
        MatchRules IRoomContent.Rules(int players)
        {
            MatchRules rules = TestMatch.Rules();
            if (players > 4) rules.BankPerResource = 24;
            return rules;
        }

        ulong IRoomContent.Fingerprint => Version;
        void IRoomLink.Send(ulong connection, byte[] message) => _mail.Enqueue((connection, message));
        void IRoomLink.Close(ulong connection) => _mail.Enqueue((connection, null));

        public Copy Connect()
        {
            var copy = new Copy { Connection = _next++ };
            copy.Client = new RoomClient(this, message => { if (copy.Open) Host.Receive(copy.Connection, message); });
            copy.Client.MatchStarted += s => { copy.State = s; copy.Starts++; };
            copy.Client.Updated += u => { copy.State = u.State; copy.Events.AddRange(u.Events); if (u.IsAnswer) copy.Answers++; };
            copy.Client.Refused += copy.Refusals.Add;
            copy.Client.Rejected += reason => copy.Rejected = reason;
            _copies.Add(copy.Connection, copy);
            Host.Connected(copy.Connection);
            return copy;
        }

        public Copy Join(string name, string token = "")
        {
            Copy copy = Connect();
            copy.Client.Introduce(name, token);
            Deliver();
            return copy;
        }

        public void Deliver()
        {
            while (_mail.Count > 0)
            {
                (ulong to, byte[] message) = _mail.Dequeue();
                Copy copy = _copies[to];
                if (!copy.Open) continue;
                if (message == null) copy.Open = false;
                else
                {
                    copy.Received.Add(message);
                    copy.Client.Receive(message);
                }
            }
        }

        public void Drop(Copy copy)
        {
            copy.Open = false;
            Host.Disconnected(copy.Connection);
            Deliver();
        }

        public void Wait(double seconds, double step = 0.5)
        {
            for (double t = 0; t < seconds - 1e-6; t += step)
            {
                Host.Tick(step);
                Deliver();
            }
        }

        public Copy[] Start(int players, int turnSeconds = 0)
        {
            Copy[] all = Enumerable.Range(0, players).Select(i => Join("P" + i)).ToArray();
            if (turnSeconds > 0) all[0].Client.ChangeSettings(5, turnSeconds);
            foreach (Copy c in all) c.Client.SetReady(true);
            all[0].Client.StartMatch();
            Deliver();
            Assert.That(all.All(c => c.State != null), "everyone got the match");
            return all;
        }

        /// <summary>The player it is up to asks for something, seeing only their own copy.</summary>
        public void Step(Copy[] all, DevTools.ScriptedPlayer script)
        {
            int seat = Host.State.SeatToAct;
            all[seat].Client.Submit(script.Next(all[seat].State));
            Host.Tick(0.2); // refills the message allowance
            Deliver();
        }

        public void PlayUntil(Copy[] all, DevTools.ScriptedPlayer script, Func<MatchState, bool> reached)
        {
            for (int i = 0; !reached(Host.State); i++)
            {
                Assert.That(i, Is.LessThan(20000));
                Assert.That(Host.State.Phase, Is.Not.EqualTo(MatchPhase.Finished), "ended before the wanted moment");
                Step(all, script);
            }
        }

        /// <summary>Goes on without the absent seat until its next turn begins.</summary>
        public void PlayUntilPresent(Copy[] all, DevTools.ScriptedPlayer script, int absent)
        {
            int turn = Host.State.Turn;
            for (int i = 0; !(Host.State.CurrentPlayer == absent && Host.State.Phase == MatchPhase.Roll && Host.State.Turn > turn); i++)
            {
                Assert.That(i, Is.LessThan(2000));
                if (Host.State.SeatToAct == absent) Wait(0.5);
                else Step(all, script);
            }
        }
    }
}
