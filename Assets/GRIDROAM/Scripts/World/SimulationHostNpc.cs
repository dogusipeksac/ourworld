using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Dedicated 3D host / coordinator NPC standing at a simulation or job kiosk so players
    /// interact with a living character rather than clicking on an empty desk or sign.
    /// Automatically removes physics colliders so vehicle lanes and standing spots stay 100% clear,
    /// turns smoothly toward Deniz on approach, waves, and speaks contextual 3D greeting bubbles.
    /// </summary>
    public sealed class SimulationHostNpc : MonoBehaviour
    {
        public string DisplayName { get; private set; } = "Görevli";
        public ProceduralHumanoid Humanoid => _humanoid;

        private CharacterArchetype _archetype;
        private Color _shirtColor;
        private Color _pantsColor;
        private int _paletteSeed;
        private string _ambientGreetingTr;
        private string _ambientGreetingEn;
        private bool _snapToGround;

        private ProceduralHumanoid _humanoid;
        private Quaternion _homeLocalRotation;
        private float _spawnRetryTimer;
        private float _farCheckTimer;
        private float _nextWaveGreetingAt;
        private bool _playerWasClose;
        private bool _groundSnapped;

        public static SimulationHostNpc Spawn(
            Transform parent,
            string objectName,
            Vector3 localPosition,
            float localYaw,
            string displayName,
            CharacterArchetype archetype,
            Color shirtColor,
            Color pantsColor,
            int paletteSeed,
            string ambientGreetingTr,
            string ambientGreetingEn,
            bool snapToGround = false)
        {
            GameObject go = new GameObject(objectName);
            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            SimulationHostNpc host = go.AddComponent<SimulationHostNpc>();
            host.Configure(displayName, archetype, shirtColor, pantsColor, paletteSeed, ambientGreetingTr, ambientGreetingEn, snapToGround);
            return host;
        }

        private void Configure(
            string displayName,
            CharacterArchetype archetype,
            Color shirtColor,
            Color pantsColor,
            int paletteSeed,
            string ambientGreetingTr,
            string ambientGreetingEn,
            bool snapToGround)
        {
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Görevli" : displayName;
            _archetype = archetype;
            _shirtColor = shirtColor;
            _pantsColor = pantsColor;
            _paletteSeed = Mathf.Abs(paletteSeed);
            _ambientGreetingTr = ambientGreetingTr ?? string.Empty;
            _ambientGreetingEn = ambientGreetingEn ?? string.Empty;
            _snapToGround = snapToGround;
            _homeLocalRotation = transform.localRotation;

            TrySnapToGround();
            TryBuildHumanoid();
        }

        private void TrySnapToGround()
        {
            if (!_snapToGround || _groundSnapped) return;
            Vector3 origin = transform.position + Vector3.up * 3.5f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.85f)
                {
                    Vector3 p = transform.position;
                    p.y = hit.point.y;
                    transform.position = p;
                    _groundSnapped = true;
                }
            }
        }

        private void TryBuildHumanoid()
        {
            if (_humanoid != null) return;

            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null && !MixamoNpcSkin.Enabled) return;

            Color hair = _archetype == CharacterArchetype.ElderMale || _archetype == CharacterArchetype.ElderFemale
                ? RealisticCharacterFactory.SilverElderHair
                : RealisticCharacterFactory.DiverseHairPalette[_paletteSeed % RealisticCharacterFactory.DiverseHairPalette.Length];
            Color skin = RealisticCharacterFactory.DiverseSkinPalette[(_paletteSeed * 3 + 1) % RealisticCharacterFactory.DiverseSkinPalette.Length];

            _humanoid = RealisticCharacterFactory.BuildCharacter(
                transform,
                _archetype,
                template,
                _shirtColor,
                _pantsColor,
                hair,
                skin,
                height: 1.77f,
                displayNameHint: DisplayName);

            if (_humanoid == null) return;

            _humanoid.transform.localPosition = Vector3.zero;
            _humanoid.transform.localRotation = Quaternion.identity;
            _humanoid.SetAutoRandomWave(false);
            _humanoid.SetLocomotion(0f, true, 0f);

            Collider[] cols = _humanoid.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Destroy(cols[i]);
            }
        }

        public void FaceAndTalkToPlayer(Vector3 playerWorldPos, float talkSeconds = 3.8f)
        {
            TryBuildHumanoid();
            Vector3 toPlayer = playerWorldPos - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.04f)
            {
                transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }
            if (_humanoid != null)
            {
                _humanoid.SetLookAtPoint(true, playerWorldPos + Vector3.up * 1.54f);
                _humanoid.SetTalking(true, talkSeconds);
            }
        }

        public void WaveAndSay(string line, float duration = 3.4f, NpcBubbleMood mood = NpcBubbleMood.Friendly)
        {
            TryBuildHumanoid();
            if (_humanoid != null && !_humanoid.IsSitting)
            {
                _humanoid.PlayWave();
            }
            if (!string.IsNullOrWhiteSpace(line))
            {
                NpcSpeechBubbleManager.Say(transform, DisplayName, line, duration, mood, 2.08f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_snapToGround && !_groundSnapped)
            {
                TrySnapToGround();
            }

            if (_humanoid == null)
            {
                _spawnRetryTimer -= dt;
                if (_spawnRetryTimer <= 0f)
                {
                    _spawnRetryTimer = 0.35f;
                    TryBuildHumanoid();
                }
                return;
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (_farCheckTimer > 0f)
            {
                _farCheckTimer -= dt;
                return;
            }

            Vector3 playerPos = mode.ActiveWorldPosition;
            Vector3 delta = playerPos - transform.position;
            delta.y = 0f;
            float distSq = delta.sqrMagnitude;

            if (distSq > 18f * 18f)
            {
                _farCheckTimer = 0.30f;
                if (_playerWasClose)
                {
                    _playerWasClose = false;
                    _humanoid.SetLookAtPoint(false, Vector3.zero);
                    transform.localRotation = _homeLocalRotation;
                }
                return;
            }

            if (distSq <= 7.8f * 7.8f)
            {
                if (delta.sqrMagnitude > 0.06f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-5.5f * dt));
                }
                _humanoid.SetLookAtPoint(true, playerPos + Vector3.up * 1.54f);

                if (!_playerWasClose && distSq <= 6.0f * 6.0f)
                {
                    _playerWasClose = true;
                    if (mode.CurrentMode == ControlMode.OnFoot && !mode.IsModalLocked && Time.time >= _nextWaveGreetingAt)
                    {
                        _nextWaveGreetingAt = Time.time + 26f;
                        _humanoid.PlayWave();
                        string greet = LocalizationService.IsEnglish ? _ambientGreetingEn : _ambientGreetingTr;
                        if (!string.IsNullOrWhiteSpace(greet))
                        {
                            NpcSpeechBubbleManager.Say(transform, DisplayName, greet, 3.5f, NpcBubbleMood.Friendly, 2.08f);
                        }
                    }
                }
            }
            else
            {
                _playerWasClose = false;
                _humanoid.SetLookAtPoint(false, Vector3.zero);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, _homeLocalRotation, 1f - Mathf.Exp(-4.2f * dt));
            }
        }
    }
}
