using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Diving
{
    // One passing animal at a time. These animals are outside the spear/catch pool.
    internal sealed class MarineEncounter
    {
        private readonly Transform _body;
        private readonly MeshRenderer _renderer;
        private readonly MeshFilter _filter;
        private readonly Dictionary<MarineSpecies, Mesh> _models = new Dictionary<MarineSpecies, Mesh>();
        private readonly MaterialPropertyBlock _properties = new MaterialPropertyBlock();
        private static readonly int Swim = Shader.PropertyToID("_Swim");
        private static readonly int Vertical = Shader.PropertyToID("_Vertical");
        private MarineSpecies _species;
        private bool _rolled, _attack;
        private float _delay, _elapsed, _length, _phase;
        private Vector3 _course, _target;
        public bool Warning => _attack;

        public MarineEncounter(Transform parent, Material material)
        {
            var go = new GameObject("MarineVisitor");
            _body = go.transform;
            _body.SetParent(parent,false);
            _filter = go.AddComponent<MeshFilter>();
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
        }

        public void Dispose()
        {
            foreach (Mesh model in _models.Values) if (model != null) Object.Destroy(model);
            _models.Clear();
        }

        public void Reset()
        {
            _rolled = false;
            Hide(0);
        }

        private void Hide(float delay)
        {
            _attack = false;
            _delay = delay;
            if (_body.gameObject.activeSelf) _body.gameObject.SetActive(false);
        }

        private static bool ClearWater(Vector3 p, float clearance)
        {
            bool openSea = BosphorusBathymetry.InStrait(p.x, p.z) || IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) > 2f;
            return openSea &&
                WaterZone.TrySampleWater(p,out float surface,out float floor) &&
                surface < .5f && p.y < surface-clearance && p.y > floor+clearance;
        }

        private void Begin(DiveSystem dive)
        {
            var tuning = DiveTuning.Get;
            bool attack = !_rolled && Random.value < tuning.sharkAttackChance;
            _rolled = true;
            float roll = Random.value;
            _species = attack || roll < .22f ? MarineSpecies.Shark :
                roll < .44f && dive.Depth > 6.5f ? MarineSpecies.Hammerhead :
                roll < .68f && dive.Depth > 6f ? MarineSpecies.Whale : MarineSpecies.Dolphin;
            bool whale = _species == MarineSpecies.Whale;
            _length = whale ? 8.5f : _species == MarineSpecies.Hammerhead ? 3.85f : _species == MarineSpecies.Shark ? 3.2f : 2.4f;
            Vector3 forward = dive.Foot.transform.forward;
            forward.y = 0;
            forward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up,forward) * (Random.value < .5f ? 1 : -1);
            _target = dive.Centre;
            // Keep a passing animal clear of the bottom when the diver is collecting items.
            if (!attack) _target.y = Mathf.Max(_target.y, dive.FloorY + _length*.27f);
            Vector3 start = _target + forward*(whale ? 14f : 9f) + side*(whale ? 17f : 10f);
            _course = attack ? (_target-start).normalized : -side;
            float clearance = _length*.23f;
            for (int i=0; i<=8; i++)
            {
                if (ClearWater(start + _course*(i*2f),clearance)) continue;
                Hide(3f);
                return;
            }
            _attack = attack;
            _elapsed = _phase = 0;
            if (!_models.TryGetValue(_species, out Mesh mesh) || mesh == null)
                _models[_species] = mesh = MarineModels.Build(_species);
            _filter.sharedMesh = mesh;
            _body.localScale = Vector3.one*_length;
            _body.SetPositionAndRotation(start,Quaternion.LookRotation(_course));
            _body.gameObject.SetActive(true);
            if (_attack) DiveAudio.Click();
        }

        public void Tick(DiveSystem dive, float dt)
        {
            if (!dive.Salt || dive.Depth < 1.4f) { Hide(0); return; }
            if (MainMenuController.IsMenuActive || PlayerModeController.Instance == null ||
                PlayerModeController.Instance.IsModalLocked) return;
            if (!_body.gameObject.activeSelf)
            {
                _delay -= dt;
                if (_delay <= 0 && dive.Seconds > 2f) Begin(dive);
                return;
            }

            const float warningSeconds = 4f;
            dt = Mathf.Min(dt,.1f);
            _elapsed += dt;
            bool charge = _attack && _elapsed >= warningSeconds;
            bool shark = _species == MarineSpecies.Shark || _species == MarineSpecies.Hammerhead;
            float speed = charge ? 7f : _attack ? 1.1f : shark ? 2.1f : 2.75f;
            Vector3 p = _body.position + _course*(speed*dt);
            Vector3 nose = p + _course*(_length*.5f);
            if (_elapsed > 15f || !ClearWater(nose,_length*.22f) ||
                (p-dive.Centre).sqrMagnitude > 32f*32f)
            {
                Hide(5f);
                return;
            }
            _body.position = p;
            _phase += dt * (charge ? 12f : _species == MarineSpecies.Whale ? 1.7f : 4f);
            _properties.SetVector(Swim,new Vector4(_phase,charge ? .13f : .067f,0,0));
            _properties.SetFloat(Vertical,shark ? 0 : 1);
            _renderer.SetPropertyBlock(_properties);

            // Commit to the original line. A miss carries the shark past the diver.
            if (!charge) return;
            if ((nose-dive.Centre).sqrMagnitude < 1f &&
                (!Physics.Linecast(nose,dive.Centre,out RaycastHit hit,~0,QueryTriggerInteraction.Ignore) ||
                 hit.transform.IsChildOf(dive.Foot.transform)))
            {
                _attack = false;
                PlayerNeedsController.Instance?.TakeEnvironmentalDamage(DiveTuning.Get.sharkDamage,
                    p,"Köpekbalığı ısırdı!", "A shark bit you!",true);
                DiveAudio.Hit();
                dive.View.Bubbles(nose,18,.5f);
            }
            else if (Vector3.Dot(nose-_target,_course) > 1f) _attack = false;
        }
    }
}
