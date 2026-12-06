using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    /// <summary>EditMode tests for the cloud save backup codec (recovery code + Firestore payload round-trip).</summary>
    public sealed class CloudSaveCodecTests
    {
        [Test]
        public void GeneratedCodes_AreValid_Normalised_AndUnique()
        {
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < 500; i++)
            {
                string code = CloudSaveCodec.GenerateCode();
                Assert.AreEqual(CloudSaveCodec.CodeLength, code.Length);
                Assert.AreEqual(code, CloudSaveCodec.NormalizeCode(code));
                Assert.IsTrue(seen.Add(code), "Duplicate recovery code generated");
            }
        }

        [Test]
        public void NormalizeCode_AcceptsFormattedAndLookalikeInput_RejectsGarbage()
        {
            string code = CloudSaveCodec.GenerateCode();
            string formatted = CloudSaveCodec.FormatCode(code);
            Assert.AreEqual(24, formatted.Length);
            Assert.AreEqual(code, CloudSaveCodec.NormalizeCode(" " + formatted.ToLowerInvariant() + " "));

            Assert.AreEqual("0111ABCDEFGHJKMNPQRS", CloudSaveCodec.NormalizeCode("oIlL-abcd-efgh-jkmn-pqrs"));
            Assert.IsNull(CloudSaveCodec.NormalizeCode("ABCD-EFGH"));               // too short
            Assert.IsNull(CloudSaveCodec.NormalizeCode(code + "A"));                // too long
            Assert.IsNull(CloudSaveCodec.NormalizeCode("UUUU-UUUU-UUUU-UUUU-UUUU")); // U not in alphabet
            Assert.IsNull(CloudSaveCodec.NormalizeCode(null));
        }

        [Test]
        public void CodeToDocId_IsStableLowercaseSha256Hex()
        {
            string id = CloudSaveCodec.CodeToDocId("ABCDEFGHJKMNPQRSTVWX");
            Assert.AreEqual(64, id.Length);
            StringAssert.IsMatch("^[0-9a-f]{64}$", id);
            Assert.AreEqual(id, CloudSaveCodec.CodeToDocId("ABCDEFGHJKMNPQRSTVWX"));
            Assert.AreNotEqual(id, CloudSaveCodec.CodeToDocId("ABCDEFGHJKMNPQRSTVWY"));
        }

        [Test]
        public void SaveData_RoundTrips_ThroughFirestorePayload()
        {
            SaveData data = new SaveData { money = 4321, totalPlayTimeSeconds = 7200f, bestFishName = "Lüfer \"büyük\" \\ \n" };
            data.completedMissionIds.Add("m01_test");
            string saveJson = JsonUtility.ToJson(data, false);

            long ticks = 638700000000000000L;
            string fields = CloudSaveCodec.BuildFieldsJson(saveJson, ticks, data.schemaVersion, 7200, data.money, 1,
                "1.0.15", "Android", "dev123", "uid456");
            // Firestore answers with {"name":..., "fields":{...}} (pretty-printed); simulate that shape.
            string response = "{\n  \"name\": \"projects/p/databases/(default)/documents/recovery/x\",\n  \"fields\": " + fields + "\n}";

            CloudSaveSnapshot snap = CloudSaveCodec.ParseDocument(response);
            Assert.IsNotNull(snap);
            Assert.AreEqual(saveJson, snap.SaveJson);
            Assert.AreEqual(ticks, snap.SavedAtTicks);
            Assert.AreEqual(4321, snap.Money);
            Assert.AreEqual(1, snap.Missions);
            Assert.AreEqual(7200, snap.PlaySeconds);
            Assert.AreEqual("dev123", snap.DeviceId);

            SaveData back = JsonUtility.FromJson<SaveData>(snap.SaveJson);
            Assert.AreEqual(4321, back.money);
            Assert.AreEqual(data.bestFishName, back.bestFishName);
            CollectionAssert.Contains(back.completedMissionIds, "m01_test");
        }

        [Test]
        public void ProgressResetGuard_BlocksOnlyBigPlayTimeDrops()
        {
            Assert.IsTrue(CloudSaveCodec.LooksLikeProgressReset(7200, 0));      // new game after 2 h
            Assert.IsTrue(CloudSaveCodec.LooksLikeProgressReset(7200, 1000));
            Assert.IsFalse(CloudSaveCodec.LooksLikeProgressReset(7200, 7300));  // normal growth
            Assert.IsFalse(CloudSaveCodec.LooksLikeProgressReset(7200, 6950));  // small drift
            Assert.IsFalse(CloudSaveCodec.LooksLikeProgressReset(300, 0));      // too little at stake
            Assert.IsFalse(CloudSaveCodec.LooksLikeProgressReset(0, 0));        // never uploaded
        }

        [Test]
        public void RetryDelay_GrowsExponentially_AndIsCapped()
        {
            Assert.AreEqual(60f, CloudSaveCodec.RetryDelaySeconds(0, 60f));
            Assert.AreEqual(120f, CloudSaveCodec.RetryDelaySeconds(1, 60f));
            Assert.AreEqual(480f, CloudSaveCodec.RetryDelaySeconds(3, 60f));
            Assert.AreEqual(900f, CloudSaveCodec.RetryDelaySeconds(16, 60f));
        }

        [Test]
        public void CommitBody_WritesBothDocuments()
        {
            string body = CloudSaveCodec.BuildCommitJson("proj", "{}", "saves/u1", "recovery/abc");
            StringAssert.Contains("projects/proj/databases/(default)/documents/saves/u1", body);
            StringAssert.Contains("projects/proj/databases/(default)/documents/recovery/abc", body);
            Assert.IsNull(CloudSaveCodec.ParseDocument("{\"error\":{\"code\":404}}"));
        }
    }
}
