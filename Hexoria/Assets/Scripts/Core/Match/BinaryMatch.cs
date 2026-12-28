using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// How board places, amounts and lists are written. Shared by snapshots and network messages. Readers throw
    /// <see cref="InvalidDataException"/> for values that cannot exist, because the bytes may come from someone else.
    /// </summary>
    internal static class BinaryMatch
    {
        private const int LongestList = 10000;
        private const int MostKinds = 32;

        /// <summary>Bytes for names, tokens and the like.</summary>
        public const int LongestText = 256;

        public static void WriteHex(this BinaryWriter w, HexCoord hex)
        {
            w.Write(hex.Q);
            w.Write(hex.R);
        }

        public static void WriteVertex(this BinaryWriter w, VertexCoord vertex)
        {
            w.WriteHex(vertex.Hex);
            w.Write((byte)vertex.Side);
        }

        public static void WriteEdge(this BinaryWriter w, EdgeCoord edge)
        {
            w.WriteHex(edge.Hex);
            w.Write(edge.Direction);
        }

        /// <summary>Exactly this many positions; the reader has to know the number.</summary>
        public static void WriteCounts(this BinaryWriter w, Bundle bundle, int kinds)
        {
            for (int i = 0; i < kinds; i++) w.Write(bundle[i]);
        }

        /// <summary>Stores its own length.</summary>
        public static void WriteBundle(this BinaryWriter w, Bundle bundle)
        {
            w.Write((byte)bundle.Length);
            w.WriteCounts(bundle, bundle.Length);
        }

        public static void WriteInts(this BinaryWriter w, IReadOnlyList<int> values)
        {
            w.Write(values.Count);
            foreach (int v in values) w.Write(v);
        }

        /// <summary>
        /// Like ReadString, which believes the length it is told and may ask for gigabytes before it notices that they never come.
        /// </summary>
        public static string ReadText(this BinaryReader r, int longest)
        {
            int length = 0;
            for (int shift = 0; ; shift += 7)
            {
                if (shift > 28) throw new InvalidDataException("Bad text length.");
                byte part = r.ReadByte();
                length |= (part & 127) << shift;
                if (part < 128) break;
            }
            if (length < 0 || length > longest) throw new InvalidDataException("Bad text length.");
            byte[] bytes = r.ReadBytes(length);
            if (bytes.Length != length) throw new InvalidDataException("The text is cut off.");
            return System.Text.Encoding.UTF8.GetString(bytes);
        }

        public static HexCoord ReadHex(this BinaryReader r) => new HexCoord(r.ReadInt32(), r.ReadInt32());

        public static VertexCoord ReadVertex(this BinaryReader r)
        {
            HexCoord hex = r.ReadHex();
            byte side = r.ReadByte();
            if (side > (byte)VertexSide.South) throw new InvalidDataException("Bad corner.");
            return new VertexCoord(hex, (VertexSide)side);
        }

        public static EdgeCoord ReadEdge(this BinaryReader r)
        {
            HexCoord hex = r.ReadHex();
            int direction = r.ReadInt32();
            if (direction < 0 || direction > 2) throw new InvalidDataException("Bad edge.");
            return hex.Edge(direction);
        }

        public static Bundle ReadCounts(this BinaryReader r, int kinds)
        {
            var counts = new int[kinds];
            for (int i = 0; i < kinds; i++) counts[i] = r.ReadInt32();
            return new Bundle(counts);
        }

        public static Bundle ReadBundle(this BinaryReader r)
        {
            int kinds = r.ReadByte();
            if (kinds > MostKinds) throw new InvalidDataException("Bad amount.");
            return r.ReadCounts(kinds);
        }

        public static int[] ReadInts(this BinaryReader r, int longest = LongestList)
        {
            int count = r.ReadInt32();
            if (count < 0 || count > longest) throw new InvalidDataException("Bad list length.");
            var values = new int[count];
            for (int i = 0; i < count; i++) values[i] = r.ReadInt32();
            return values;
        }
    }
}
