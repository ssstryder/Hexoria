using Hexoria.Core.Online;
using NUnit.Framework;

namespace Hexoria.Tests
{
    public class WebInviteTests
    {
        [Test]
        public void SharesOnlyTheRoomAndKeepsTheHostingPath()
        {
            string link = WebInvite.Create("https://jogar.tugle.pt/game/?other=1#room=OLD", "A8B34C");
            Assert.That(link, Is.EqualTo("https://jogar.tugle.pt/game/#room=A8B34C"));
            Assert.That(WebInvite.Read(link), Is.EqualTo("A8B34C"));
            Assert.That(WebInvite.Read("http://localhost:9000/#room=abcd12"), Is.EqualTo("ABCD12"));
        }

        [TestCase("HR-0123456789ABCDEF.ABC123")]
        [TestCase("HX-secret")]
        [TestCase("192.168.1.1")]
        [TestCase("ABCDEFGHIJKLM")]
        [TestCase("ABC&other=Z")]
        [TestCase("")]
        public void NeverSharesOrOpensOtherInvites(string value)
        {
            const string page = "https://jogar.tugle.pt/";
            Assert.That(WebInvite.Create(page, value), Is.Empty);
            Assert.That(WebInvite.Read(page + "#room=" + value), Is.Empty);
        }
    }
}
