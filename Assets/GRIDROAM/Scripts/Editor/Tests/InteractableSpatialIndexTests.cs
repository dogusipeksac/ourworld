using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class InteractableSpatialIndexTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }
            _created.Clear();
        }

        private InteractableTrigger CreateTrigger(
            string name,
            InteractableKind kind,
            Vector3 position,
            float radius = 3f,
            bool movesAtRuntime = false)
        {
            var go = new GameObject(name);
            _created.Add(go);
            go.transform.position = position;
            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(kind, name, "ui.btn.open", radius);
            trig.MovesAtRuntime = movesAtRuntime;
            return trig;
        }

        [Test]
        public void StaticKindTriggerMoved100mAfterRebuild_IsPromotedByAuditSliceAndFound()
        {
            var index = new InteractableSpatialIndex();
            const int totalCount = 60; // > DefaultAuditSliceSize (48) to verify slice rotation
            var triggers = new InteractableTrigger[totalCount];
            for (int i = 0; i < totalCount; i++)
            {
                triggers[i] = CreateTrigger($"static_door_{i}", InteractableKind.Door, new Vector3(i * 0.1f, 0f, 0f), 2.5f);
            }

            InteractableTrigger moved = triggers[totalCount - 1];
            index.Rebuild(triggers);
            Assert.That(index.StaticCount, Is.EqualTo(totalCount));
            Assert.That(index.DynamicCount, Is.EqualTo(0));

            // Move the static-kind trigger 100 m away after the spatial index was built.
            Vector3 newPos = new Vector3(100f, 0f, 0f);
            moved.transform.position = newPos;

            // Two 48-entry slices cover all 60 static entries.
            int promoted = index.AuditStaticSlice(InteractableSpatialIndex.DefaultAuditSliceSize);
            promoted += index.AuditStaticSlice(InteractableSpatialIndex.DefaultAuditSliceSize);

            Assert.That(promoted, Is.EqualTo(1));
            Assert.That(index.StaticCount, Is.EqualTo(totalCount - 1));
            Assert.That(index.DynamicCount, Is.EqualTo(1));

            var results = new List<InteractableTrigger>(64);
            index.CollectCandidates(newPos, now: 1f, results);
            Assert.That(results, Contains.Item(moved), "Moved trigger must be found at its new 100 m position.");

            // Old static bucket at origin must no longer hold the promoted trigger.
            index.CollectCandidates(Vector3.zero, now: 2f, results);
            Assert.That(results, Has.No.Member(moved), "Promoted trigger must be removed from its old static bucket.");
        }

        [Test]
        public void MovesAtRuntimeTrigger_IsDynamicImmediatelyAndFoundAfter100mMove()
        {
            var index = new InteractableSpatialIndex();
            InteractableTrigger door = CreateTrigger("city_door", InteractableKind.Door, Vector3.zero, 2.3f, movesAtRuntime: true);

            index.Rebuild(new[] { door });
            Assert.That(index.StaticCount, Is.EqualTo(0));
            Assert.That(index.DynamicCount, Is.EqualTo(1));

            Vector3 farPos = new Vector3(100f, 0f, 0f);
            door.transform.position = farPos;

            var results = new List<InteractableTrigger>(16);
            index.CollectCandidates(farPos, now: 1f, results);
            Assert.That(results, Contains.Item(door));
        }

        [Test]
        public void StaticTriggerRadiusExpandedAfterRebuild_IsFoundBeyondOriginalCellSpan()
        {
            var index = new InteractableSpatialIndex();
            // Cell 2 along +X (x = 40 m) is outside default +/-1 cell span around origin (cells -1..+1 cover [-16, 32)).
            InteractableTrigger trig = CreateTrigger("expanding_trigger", InteractableKind.InspectObject, new Vector3(40f, 0f, 0f), 2f);
            index.Rebuild(new[] { trig });

            var results = new List<InteractableTrigger>(16);
            index.CollectCandidates(Vector3.zero, now: 0f, results);
            Assert.That(results, Has.No.Member(trig));

            // Expand radius via Configure and verify audit slice alone updates MaxStaticRadius.
            trig.Configure(InteractableKind.InspectObject, "expanding_trigger", "ui.btn.inspect", 45f);
            index.AuditStaticSlice();

            Assert.That(index.MaxStaticRadius, Is.GreaterThanOrEqualTo(45f));
            index.CollectCandidates(Vector3.zero, now: 1f, results);
            Assert.That(results, Contains.Item(trig));
        }

        [Test]
        public void RuntimeCreatedTrigger_RegisteredAfterRebuild_IsFoundImmediately()
        {
            var index = new InteractableSpatialIndex();
            index.Rebuild(System.Array.Empty<InteractableTrigger>());

            InteractableTrigger lateDoor = CreateTrigger("city_exit", InteractableKind.Door, new Vector3(50f, 0f, -20f), 1.7f, movesAtRuntime: true);
            bool added = index.RegisterIfMissing(lateDoor);
            Assert.That(added, Is.True);

            var results = new List<InteractableTrigger>(16);
            index.CollectCandidates(new Vector3(50f, 0f, -20f), now: 0f, results);
            Assert.That(results, Contains.Item(lateDoor));
        }
    }
}
