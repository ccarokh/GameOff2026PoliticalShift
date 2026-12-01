using System;
using System.IO;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Savegames.Tests
{
    /// <summary>
    /// The encrypted savegames (#3655): what was written is read back as it was, and a savegame
    /// that can't be read - written with another pass phrase, as every one from before the key
    /// was renamed, or cut short - counts as none: null, no exception, nothing in the console.
    /// In a folder of their own, never the player's or the editor's savegames.
    /// </summary>
    public class EncryptedSavegameServiceTests
    {
        private const string Json = "{\"Version\":1,\"Party\":\"Blue\",\"Results\":[\"Won\",\"Lost\"],\"Note\":\"Wähler – ok\"}";

        private string m_Folder;

        [SetUp]
        public void SetUp()
        {
            m_Folder = Path.Combine(Path.GetTempPath(), "EncryptedSavegameServiceTests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_Folder))
                Directory.Delete(m_Folder, true);
        }

        private EncryptedSavegameService Service(string passPhrase)
        {
            var service = new EncryptedSavegameService(m_Folder);
            service.SetPassPhrase(passPhrase);
            return service;
        }

        [Test]
        public void WhatWasWritten_IsReadBackAsItWas()
        {
            Service("one key").WriteSavegameData(Json, "campaign");

            Assert.AreEqual(Json, Service("one key").ReadSavegameData("campaign"), "no padding left over");
            Assert.IsTrue(File.Exists(Path.Combine(m_Folder, "campaign.sav")), "in the folder given, nowhere else");
        }

        [Test]
        public void ASavegameWithAnotherKey_CountsAsNone_WithoutAnError()
        {
            // Many keys and lengths: the noise a wrong key decrypts to never passes for a savegame.
            for (int i = 0; i < 64; i++)
            {
                string data = Json + new string('x', i * 7);
                Service("the key before " + i).WriteSavegameData(data, "slot" + i);
                Assert.IsNull(Service("the key now").ReadSavegameData("slot" + i), $"slot {i}");
                Assert.AreEqual(data, Service("the key before " + i).ReadSavegameData("slot" + i), $"slot {i} with its own key");
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ABrokenFile_CountsAsNone_WithoutAnError()
        {
            Directory.CreateDirectory(m_Folder);
            var random = new Random(3655);
            foreach (int length in new[] { 0, 5, 16, 37, 48, 1000 })
            {
                var bytes = new byte[length];
                random.NextBytes(bytes);
                File.WriteAllBytes(Path.Combine(m_Folder, $"broken{length}.sav"), bytes);
                Assert.IsNull(Service("a key").ReadSavegameData($"broken{length}"), $"{length} bytes");
            }

            Assert.IsNull(Service("a key").ReadSavegameData("missing"), "no file");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void AnEmptySavegame_CountsAsNone()
        {
            Service("a key").WriteSavegameData(string.Empty, "empty");
            Assert.IsNull(Service("a key").ReadSavegameData("empty"));
        }
    }
}
