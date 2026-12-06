using NUnit.Framework;
using UnityToRebelFork.Editor;

namespace UnityToRebelFork.Tests
{
    public class ClipNamingTests
    {
        [Test]
        public void AFileWithAnAtIsNamedAfterThePartAfterIt()
        {
            Assert.AreEqual("WalkForward", ClipNaming.Name("Protof-Actress@WalkForward", "mixamo.com", 1));
            Assert.AreEqual("Moves_Run", ClipNaming.Name("Hero@Moves", "Run", 3));
        }

        [Test]
        public void TheOnlyTakeOfAFileWithoutAnAtIsNamedAfterTheFile()
        {
            // Ciber_Girl: Anim_Attack.fbx and Anim_Attack_2.fbx both hold one take "root|attack".
            Assert.AreEqual("Anim_Attack", ClipNaming.Name("Anim_Attack", "root|attack", 1));
            Assert.AreEqual("Anim_Attack_2", ClipNaming.Name("Anim_Attack_2", "root|attack", 1));
        }

        [Test]
        public void TheTakesOfAFileWithSeveralKeepTheirNames()
        {
            Assert.AreEqual("Run", ClipNaming.Name("Animations", "Run", 4));
            Assert.AreEqual("Idle", ClipNaming.Name("Idle", "Idle", 1, clipAsset: true));
        }
    }
}
