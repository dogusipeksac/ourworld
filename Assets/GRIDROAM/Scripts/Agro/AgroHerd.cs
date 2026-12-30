using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>One animal in the pasture. It goes where its needs send it: trough, water, grass, straw at night.</summary>
    public sealed class AgroAnimalActor : MonoBehaviour
    {
        public enum Mood { Idle, Walk, Graze, Eat, Drink, Sleep, Social, Held }
        public AgroAnimal Data; public AnimalDef Def; public Mood State { get; private set; } = Mood.Idle; public bool Hold;
        private SkeletalClipPlayer _skel; private Transform _body, _head, _tail; private readonly List<Transform> _legs = new List<Transform>(); private Vector3 _goal; private Mood _next; private float _timer, _phase, _size = -1f, _call, _height; private string _clip = ""; private FarmBuildingDef _home; private InteractableTrigger _prompt; private TextMesh _z; private AudioSource _voice; private float _greet;
        private string _lastZText = ""; private Color _lastZColor = new Color(-1f, -1f, -1f, -1f); private string _lastPromptName; private string _lastPromptState;
        private static Camera _cachedCam;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAnimalStatics() => _cachedCam = null;
        private static Camera MainCam() { if (_cachedCam == null || !_cachedCam.isActiveAndEnabled) _cachedCam = Camera.main; return _cachedCam; }
        private static bool En => LocalizationService.IsEnglish; private static Material M(float r, float g, float b, float s = .15f) => SimKit.Mat(new Color(r, g, b), s);

        public static AgroAnimalActor Create(AgroAnimal a, Transform parent)
        {
            var go = new GameObject("Agro_" + a.kind + "_" + a.uid); go.transform.SetParent(parent, false); var x = go.AddComponent<AgroAnimalActor>(); x.Data = a; x.Def = AgroCatalog.Animal(a.kind); x.Build(); return x;
        }

        private void Build()
        {
            _home = AgroCatalog.Building(Def.building); Random.State keep = Random.state; Random.InitState(Data.uid * 7919); _body = SimKit.Group("Body", transform); string model = Def.look == "cow" ? "OW_Cow" : Def.look == "sheep" ? "OW_Sheep" : Def.look == "goat" ? "OW_FarmGoat" : Def.look == "chicken" ? "OW_Chicken" : null;
            if (model != null && !(Def.look == "chicken" && Data.ageDays < Def.adultDays))
            {
                GameObject fbx = OurWorldModelLibrary.InstantiateModel(model, _body, Vector3.zero, Quaternion.identity); if (fbx != null) { _skel = fbx.AddComponent<SkeletalClipPlayer>(); if (!_skel.Initialize(model, "Idle", Data.uid * .37f)) _skel = null; Color tint = Data.kind == "beef_cow" ? new Color(.62f, .4f, .28f) : Def.look == "goat" && Data.uid % 3 == 0 ? new Color(.75f, .62f, .5f) : Def.look == "chicken" && !Data.female ? new Color(.85f, .45f, .3f) : Color.white; if (Data.kind == "dairy_cow") Holstein(fbx); if (tint != Color.white) foreach (Renderer r in fbx.GetComponentsInChildren<Renderer>()) { Material[] ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].HasProperty("_BaseColor")) { ms[i] = new Material(ms[i]); ms[i].SetColor("_BaseColor", ms[i].GetColor("_BaseColor") * tint); } r.sharedMaterials = ms; } }
            }
            if (_skel == null && _body.childCount == 0) Shape(); Bounds b = new Bounds(transform.position, Vector3.zero); foreach (Renderer r in GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds); _height = Mathf.Clamp(b.size.y, .2f, 2.2f); Sizing();
            float rad = Mathf.Clamp(_height * .32f, .1f, .5f); WorldPhysicsSolidifier.EnsureKinematicActorPhysics(gameObject, rad, Mathf.Max(rad * 2f, _height), _height * .5f); _prompt = SimKit.Prompt("agro_animal_" + Data.uid, transform, new Vector3(0f, .2f, 0f), 1.9f + rad, Data.name, Data.name);
            _z = SimKit.Sign("", transform, new Vector3(0f, _height + .35f, 0f), 0f, .05f, new Color(.9f, .95f, 1f)); _voice = SimAudio.Source(gameObject, false); _voice.maxDistance = 24f; _voice.clip = Voice(Def.look); _voice.pitch = Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(Data.weight / Def.weight)); _call = Random.Range(3f, 25f); transform.position = Place(); transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f); Random.state = keep;
        }

        /// <summary>Dairy cows are black and white: only the coloured coat is darkened.</summary>
        private static void Holstein(GameObject fbx) { foreach (Renderer r in fbx.GetComponentsInChildren<Renderer>()) { Material[] ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) { if (ms[i] == null || !ms[i].HasProperty("_BaseColor")) continue; Color.RGBToHSV(ms[i].GetColor("_BaseColor"), out float h, out float sat, out float v); if (sat > .45f && v < .8f) { ms[i] = new Material(ms[i]); ms[i].SetColor("_BaseColor", new Color(.07f, .065f, .07f)); } } r.sharedMaterials = ms; } }

        private void Sizing() { float s = Def.size * Mathf.Lerp(.38f, 1f, Mathf.Clamp01(Data.weight / Def.weight * 1.1f)); if (Mathf.Abs(s - _size) < .01f) return; _size = s; _body.localScale = Vector3.one * s; }

        // --- Shapes for kinds without a model -----------------------------------------------------------------------------

        private void Leg(float x, float z, float h, float r, Material m, Material foot) { Transform l = SimKit.Group("Leg", _body, new Vector3(x, h, z)); SimKit.Cyl("Upper", l, new Vector3(0f, -h * .3f, 0f), r, h * .62f, m); SimKit.Cyl("Lower", l, new Vector3(0f, -h * .74f, 0f), r * .68f, h * .5f, m); SimKit.Box("Foot", l, new Vector3(0f, -h + r * .5f, r * .3f), new Vector3(r * 1.7f, r, r * 2.1f), foot); _legs.Add(l); }

        private void Shape()
        {
            switch (Def.look)
            {
                case "horse":
                {
                    Material coat = Data.uid % 3 == 0 ? M(.16f, .1f, .07f, .35f) : Data.uid % 3 == 1 ? M(.42f, .23f, .11f, .35f) : M(.72f, .68f, .62f, .3f), mane = M(.09f, .06f, .05f), hoof = M(.12f, .1f, .09f, .3f); SimKit.Ball("Barrel", _body, new Vector3(0f, 1.18f, -.02f), new Vector3(.62f, .68f, 1.5f), coat); SimKit.Ball("Chest", _body, new Vector3(0f, 1.2f, .5f), new Vector3(.58f, .7f, .7f), coat); SimKit.Ball("Rump", _body, new Vector3(0f, 1.24f, -.58f), new Vector3(.64f, .7f, .74f), coat);
                    _head = SimKit.Group("Neck", _body, new Vector3(0f, 1.38f, .68f)); SimKit.Cyl("NeckMesh", _head, new Vector3(0f, .3f, .2f), .15f, .85f, coat, false, Quaternion.Euler(34f, 0f, 0f)); SimKit.Ball("Skull", _head, new Vector3(0f, .66f, .5f), new Vector3(.24f, .28f, .36f), coat); SimKit.Cyl("Muzzle", _head, new Vector3(0f, .54f, .72f), .085f, .42f, coat, false, Quaternion.Euler(122f, 0f, 0f)); SimKit.Ball("Nose", _head, new Vector3(0f, .44f, .88f), new Vector3(.16f, .15f, .16f), mane); foreach (float x in new[] { -.08f, .08f }) { SimKit.Box("Ear", _head, new Vector3(x, .86f, .42f), new Vector3(.05f, .15f, .04f), coat); SimKit.Ball("Eye", _head, new Vector3(x * 1.4f, .7f, .58f), Vector3.one * .045f, M(.02f, .02f, .02f, .8f)); } for (int i = 0; i < 6; i++) SimKit.Box("Mane", _head, new Vector3(0f, .1f + i * .13f, -.04f + i * .075f), new Vector3(.05f, .2f, .16f), mane, false, Quaternion.Euler(34f, 0f, 0f));
                    _tail = SimKit.Group("Tail", _body, new Vector3(0f, 1.42f, -.92f)); SimKit.Cyl("Hair", _tail, new Vector3(0f, -.36f, -.08f), .06f, .8f, mane, false, Quaternion.Euler(12f, 0f, 0f)); foreach (float z in new[] { .55f, -.62f }) foreach (float x in new[] { -.19f, .19f }) Leg(x, z, 1f, .085f, coat, hoof); break;
                }
                case "pig":
                {
                    Material skin = Data.uid % 4 == 0 ? M(.3f, .22f, .2f, .3f) : M(.86f, .6f, .56f, .3f), dark = M(.55f, .32f, .3f); SimKit.Ball("Barrel", _body, new Vector3(0f, .52f, 0f), new Vector3(.52f, .52f, 1.08f), skin); SimKit.Ball("Rump", _body, new Vector3(0f, .54f, -.34f), new Vector3(.5f, .5f, .5f), skin); _head = SimKit.Group("Head", _body, new Vector3(0f, .58f, .46f)); SimKit.Ball("Skull", _head, new Vector3(0f, .02f, .12f), new Vector3(.34f, .32f, .38f), skin); SimKit.Cyl("Snout", _head, new Vector3(0f, -.04f, .34f), .08f, .14f, dark, false, Quaternion.Euler(90f, 0f, 0f)); foreach (float x in new[] { -.1f, .1f }) { SimKit.Box("Ear", _head, new Vector3(x * 1.2f, .17f, .1f), new Vector3(.1f, .13f, .03f), skin, false, Quaternion.Euler(38f, 0f, x * -120f)); SimKit.Ball("Eye", _head, new Vector3(x, .07f, .27f), Vector3.one * .035f, M(.02f, .02f, .02f, .8f)); }
                    _tail = SimKit.Group("Tail", _body, new Vector3(0f, .62f, -.58f)); for (int i = 0; i < 5; i++) SimKit.Ball("Curl", _tail, new Vector3(Mathf.Cos(i * 1.6f) * .035f, Mathf.Sin(i * 1.6f) * .035f, -i * .022f), Vector3.one * .04f, skin); foreach (float z in new[] { .3f, -.34f }) foreach (float x in new[] { -.16f, .16f }) Leg(x, z, .36f, .07f, skin, dark); break;
                }
                case "rabbit":
                {
                    Material fur = Data.uid % 2 == 0 ? M(.92f, .9f, .86f, .05f) : M(.62f, .56f, .5f, .05f), pink = M(.85f, .6f, .6f); SimKit.Ball("Barrel", _body, new Vector3(0f, .16f, -.03f), new Vector3(.24f, .25f, .34f), fur); SimKit.Ball("Rump", _body, new Vector3(0f, .15f, -.12f), new Vector3(.26f, .26f, .24f), fur); _head = SimKit.Group("Head", _body, new Vector3(0f, .24f, .13f)); SimKit.Ball("Skull", _head, new Vector3(0f, .02f, .03f), new Vector3(.15f, .15f, .18f), fur); SimKit.Ball("Nose", _head, new Vector3(0f, .01f, .12f), Vector3.one * .025f, pink); foreach (float x in new[] { -.035f, .035f }) { SimKit.Box("Ear", _head, new Vector3(x, .17f, -.02f), new Vector3(.035f, .2f, .02f), fur, false, Quaternion.Euler(-14f, 0f, x * -160f)); SimKit.Ball("Eye", _head, new Vector3(x * 1.8f, .05f, .08f), Vector3.one * .022f, M(.05f, .02f, .02f, .8f)); } _tail = SimKit.Group("Tail", _body, new Vector3(0f, .18f, -.24f)); SimKit.Ball("Puff", _tail, Vector3.zero, Vector3.one * .08f, M(.97f, .96f, .94f)); foreach (float z in new[] { .08f, -.12f }) foreach (float x in new[] { -.06f, .06f }) Leg(x, z, .09f, .025f, fur, fur); break;
                }
                default: // turkey, duck, chicks
                {
                    bool turkey = Def.look == "turkey", duck = Def.look == "duck", baby = Data.ageDays < Def.adultDays; float k = turkey ? 1.5f : duck ? 1.05f : 1f; Material feather = baby ? M(.95f, .82f, .3f) : turkey ? M(.16f, .11f, .08f, .4f) : duck ? Data.female ? M(.45f, .34f, .22f) : M(.82f, .82f, .8f) : M(.9f, .86f, .78f), beak = M(.9f, .55f, .12f, .4f), headM = duck && !baby && !Data.female ? M(.05f, .3f, .16f, .6f) : turkey && !baby ? M(.45f, .5f, .62f) : feather; SimKit.Ball("Barrel", _body, new Vector3(0f, .27f * k, 0f), new Vector3(.24f, .24f, .36f) * k, feather); foreach (float x in new[] { -.115f, .115f }) SimKit.Ball("Wing", _body, new Vector3(x * k, .28f * k, -.02f * k), new Vector3(.05f, .15f, .26f) * k, turkey ? M(.3f, .2f, .13f, .3f) : feather);
                    _head = SimKit.Group("Neck", _body, new Vector3(0f, .33f * k, .13f * k)); SimKit.Cyl("NeckMesh", _head, new Vector3(0f, .07f * k, .03f * k), .035f * k, .17f * k, turkey && !baby ? headM : feather, false, Quaternion.Euler(18f, 0f, 0f)); SimKit.Ball("Skull", _head, new Vector3(0f, .17f * k, .06f * k), Vector3.one * (.095f * k), headM); SimKit.Box("Beak", _head, new Vector3(0f, .16f * k, .125f * k), new Vector3(duck ? .055f : .03f, .02f, duck ? .09f : .055f) * k, beak); if (turkey && !baby) SimKit.Ball("Wattle", _head, new Vector3(0f, .09f * k, .11f * k), new Vector3(.03f, .09f, .03f) * k, M(.75f, .1f, .08f)); foreach (float x in new[] { -.035f, .035f }) SimKit.Ball("Eye", _head, new Vector3(x * k, .185f * k, .09f * k), Vector3.one * (.016f * k), M(.02f, .02f, .02f, .8f));
                    _tail = SimKit.Group("Tail", _body, new Vector3(0f, .34f * k, -.16f * k)); if (turkey && !baby && !Data.female) for (int i = 0; i < 11; i++) { Quaternion q = Quaternion.Euler(-14f, 0f, (i - 5f) * 15f); SimKit.Box("Fan", _tail, q * new Vector3(0f, .17f * k, 0f), new Vector3(.065f, .32f, .012f) * k, i % 2 == 0 ? M(.22f, .13f, .08f, .4f) : M(.38f, .22f, .12f, .4f), false, q); } else SimKit.Box("Feathers", _tail, new Vector3(0f, .02f * k, -.05f * k), new Vector3(.09f, .03f, .13f) * k, feather, false, Quaternion.Euler(24f, 0f, 0f)); foreach (float x in new[] { -.055f, .055f }) Leg(x * k, 0f, .16f * k, .013f * k, beak, beak); break;
                }
            }
        }

        // --- Behaviour ----------------------------------------------------------------------------------------------------

        private bool Shelter() { float h = Mathf.Repeat(AgroManager.Now, 24f); Sky w = AgroManager.Instance.Weather.Sky; return h < 6f || h > 21f || !Data.pasture || w == Sky.Stormy || w == Sky.Snowy; }
        private bool Night() { float h = Mathf.Repeat(AgroManager.Now, 24f); return h < 6f || h > 21f; }

        private Vector3 Place()
        {
            if (Shelter()) return new Vector3(_home.x + Random.Range(-.4f, .4f) * _home.w, 0f, _home.z + Random.Range(-.3f, .32f) * _home.l); Bounds b = AgroYard.Pasture(_home); float m = 1f; return new Vector3(Random.Range(b.min.x + m, b.max.x - m), 0f, Random.Range(b.min.z + 2.2f, b.max.z - m));
        }

        private AgroAnimalActor _friend;
        /// <summary>Young stay with their mother; others now and then visit one of their own kind.</summary>
        private bool Friend(out AgroAnimalActor f)
        {
            f = null; AgroHerd herd = AgroManager.Instance.Herd; bool young = !AgroSim.Adult(Data); if (young && Data.mother > 0) f = herd.Actor(Data.mother); if (f != null && Random.value < .7f) return true; f = null; if (Random.value > (young ? .4f : .2f)) return false;
            List<AgroAnimalActor> actors = herd.Actors;
            int count = 0;
            for (int i = 0; i < actors.Count; i++)
            {
                AgroAnimalActor x = actors[i];
                if (x != null && x != this && x.Data.kind == Data.kind && !x.Hold && x.State != Mood.Sleep) count++;
            }
            if (count == 0) return false;
            int pick = Random.Range(0, count);
            for (int i = 0; i < actors.Count; i++)
            {
                AgroAnimalActor x = actors[i];
                if (x != null && x != this && x.Data.kind == Data.kind && !x.Hold && x.State != Mood.Sleep && pick-- == 0) { f = x; return true; }
            }
            return false;
        }

        private void Decide()
        {
            AgroBuilding home = AgroSim.Building(AgroManager.S, Def.building); float side = ((Data.uid * 37) % 100 / 100f - .5f); if (home != null && Data.hunger > .3f && home.feed > .5f && !Night()) { _goal = AgroYard.FeedSpot(_home) + new Vector3(side * 2f, 0f, .7f + _height * .4f); _next = Mood.Eat; }
            else if (home != null && Data.thirst > .25f && home.water > .5f && !Night()) { _goal = AgroYard.WaterSpot(_home) + new Vector3(side * 1.4f, 0f, .7f + _height * .4f); _next = Mood.Drink; }
            else if (!Shelter() && Friend(out AgroAnimalActor f)) { _friend = f; Vector3 from = Flat(transform.position - f.transform.position); if (from.sqrMagnitude < .01f) from = Vector3.right; _goal = f.transform.position + from.normalized * ((_height + f._height) * .45f + .25f); _next = Mood.Social; if (f.State == Mood.Idle || f.State == Mood.Graze) { f._friend = this; f.State = Mood.Social; f._timer = 11f; } }
            else { _goal = Place(); _next = Night() ? Mood.Sleep : Data.sick || Random.value < .35f ? Mood.Idle : Mood.Graze; } if (Def.look == "pig" && _next == Mood.Graze && Random.value < .4f) _next = Mood.Idle; State = Mood.Walk; _timer = 0f;
        }

        public void Tick(float dt, float playerDist, Vector3 player)
        {
            Sizing(); transform.position = new Vector3(transform.position.x, -.05f, transform.position.z); _timer -= dt; _greet -= dt; bool near = playerDist < 3.2f; float speed = 0f;
            if (Hold) { State = Mood.Held; Turn(Quaternion.Euler(0f, 90f, 0f) * Flat(player - transform.position), dt * .6f); } else if (State == Mood.Held) { State = Mood.Idle; _timer = 1f; }
            switch (State)
            {
                case Mood.Walk:
                {
                    Vector3 d = Flat(_goal - transform.position); // through the open side of the shelter
                    float edge = _home.z + _home.l * .5f; bool inA = transform.position.z < edge, inB = _goal.z < edge; if (inA != inB && Mathf.Abs(transform.position.z - edge) > .4f) d = Flat(new Vector3(Mathf.Clamp(transform.position.x, _home.x - .1f * _home.w, _home.x + .12f * _home.w), 0f, edge + (inA ? .5f : -.5f)) - transform.position); else if (inA != inB) d = new Vector3(0f, 0f, inA ? 1f : -1f);
                    if (Flat(_goal - transform.position).magnitude < .25f) { State = _next; _timer = _next == Mood.Sleep ? 40f : Random.Range(5f, 13f); break; }
                    speed = Def.speed * .75f * (Data.sick ? .5f : Data.energy < .3f ? .7f : 1f) * Mathf.Lerp(.75f, 1f, _size); Turn(d, dt); if (Vector3.Angle(transform.forward, d) < 50f && !(near && Vector3.Angle(Flat(player - transform.position), transform.forward) < 45f && playerDist < 1.1f + _height * .5f)) transform.position += transform.forward * (speed * dt); else speed = 0f; if (_timer < -45f) { transform.position = _goal; _timer = 0f; } break;
                }
                case Mood.Eat: Turn(Flat(AgroYard.FeedSpot(_home) - transform.position), dt); if (_timer <= 0f) Decide(); break;
                case Mood.Drink: Turn(Flat(AgroYard.WaterSpot(_home) - transform.position), dt); if (_timer <= 0f) Decide(); break;
                case Mood.Social: if (_friend != null) Turn(Flat(_friend.transform.position - transform.position), dt); Data.happy = Mathf.Min(1f, Data.happy + dt * .0015f); if (_timer <= 0f || _friend == null) { _friend = null; Decide(); } break;
                case Mood.Sleep: if (!Night()) Decide(); break;
                case Mood.Held: break;
                default: if (near) { Turn(Flat(player - transform.position), dt * .5f); if (_greet <= 0f && Data.happy > .6f && !Data.sick) { _greet = Random.Range(9f, 18f); if (_skel != null) _skel.PlayClip("Happy", .2f, 1f); _clip = "Happy"; Call(); _timer = Mathf.Max(_timer, 2.2f); } } if (_timer <= 0f) Decide(); break;
            }
            if ((_call -= dt) <= 0f) { _call = Random.Range(14f, 45f) * (Data.hunger > .8f || Data.thirst > .8f ? .35f : 1f); if (State != Mood.Sleep && playerDist < 24f) Call(); }
            Animate(dt, speed);
            string zText = playerDist > 14f ? "" : State == Mood.Sleep ? "z z z" : Data.sick ? "+" : AgroSim.Ready(Data) ? "•" : Data.hunger > .8f || Data.thirst > .8f ? "!" : "";
            if (zText != _lastZText) { _lastZText = zText; _z.text = zText; }
            if (zText.Length > 0)
            {
                Color zCol = Data.sick ? new Color(1f, .3f, .25f) : AgroSim.Ready(Data) && State != Mood.Sleep ? new Color(1f, .85f, .3f) : new Color(.85f, .93f, 1f);
                if (zCol != _lastZColor) { _lastZColor = zCol; _z.color = zCol; }
                Camera cam = MainCam();
                if (cam != null) _z.transform.rotation = cam.transform.rotation;
            }
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        private void Turn(Vector3 d, float dt) { if (d.sqrMagnitude > .001f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 150f * dt); }

        private void Animate(float dt, float speed)
        {
            _phase += dt * (speed > 0f ? speed * 3.4f / Mathf.Max(.2f, _height * _size) : 1f); bool down = State == Mood.Graze || State == Mood.Eat || State == Mood.Drink;
            if (_skel != null)
            {
                string want = speed > .02f ? "Walk" : down ? "Eating" : State == Mood.Sleep || Data.sick ? "Idle_Headlow" : _greet > 7f ? "Happy" : "Idle"; if (want != _clip) { _clip = want; if (!_skel.PlayClip(want, .3f, want == "Walk" ? Mathf.Clamp(speed, .6f, 1.4f) : 1f)) _skel.PlayClip("Idle", .3f, .6f); } _body.localPosition = Vector3.MoveTowards(_body.localPosition, Vector3.up * (State == Mood.Sleep && Def.look == "chicken" ? -.05f : 0f), dt * .3f); return;
            }
            bool hop = Def.look == "rabbit"; for (int i = 0; i < _legs.Count; i++) { float a = speed > .02f ? Mathf.Sin(_phase * 2f + (hop ? i / 2 * 1.2f : (i == 0 || i == 3) ? 0f : Mathf.PI)) * 28f : 0f; _legs[i].localRotation = Quaternion.Slerp(_legs[i].localRotation, Quaternion.Euler(State == Mood.Sleep ? -80f : a, 0f, 0f), dt * 9f); }
            float drop = State == Mood.Sleep ? -.55f * _legs[0].localPosition.y * _size : hop && speed > .02f ? Mathf.Abs(Mathf.Sin(_phase * 2f)) * .1f : speed > .02f ? Mathf.Abs(Mathf.Sin(_phase * 2f)) * .012f : 0f; _body.localPosition = Vector3.Lerp(_body.localPosition, new Vector3(0f, drop, 0f), dt * (hop ? 18f : 5f)); float headDown = down ? (Def.look == "horse" ? 74f : Def.look == "turkey" || Def.look == "duck" ? 95f : 34f) + Mathf.Sin(_phase * 6f) * 5f : State == Mood.Sleep ? 30f : Data.sick ? 24f : Mathf.Sin(_phase * .7f) * 4f; _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(headDown, State == Mood.Idle ? Mathf.Sin(_phase * .45f) * 22f : 0f, 0f), dt * 4f); if (_tail != null) _tail.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.4f + Data.uid) * (State == Mood.Sleep ? 1f : 9f));
        }

        public void Call() { if (_voice.clip != null && !_voice.isPlaying) _voice.Play(); }
        public void Rename()
        {
            string state = AgroPanel.Condition(Data);
            if (_lastPromptName == Data.name && _lastPromptState == state) return;
            _lastPromptName = Data.name;
            _lastPromptState = state;
            string label = $"{Data.name} · {state}";
            _prompt.SetCustomPrompt(label, label);
        }

        private static readonly Dictionary<string, AudioClip> Voices = new Dictionary<string, AudioClip>();
        /// <summary>Calls made from a gliding tone with overtones and breath.</summary>
        private static AudioClip Voice(string look)
        {
            if (Voices.TryGetValue(look, out AudioClip c) && c != null) return c; (float hz, float end, float sec, float trill, float breath, int times) = look switch { "cow" => (150f, 115f, 1.5f, 0f, .12f, 1), "sheep" => (420f, 360f, .8f, 17f, .1f, 1), "goat" => (520f, 430f, .7f, 22f, .1f, 1), "horse" => (900f, 380f, 1.1f, 13f, .22f, 1), "pig" => (190f, 130f, .22f, 45f, .6f, 3), "rabbit" => (1300f, 1100f, .08f, 0f, .5f, 2), "duck" => (460f, 330f, .17f, 60f, .35f, 3), "turkey" => (520f, 300f, .7f, 26f, .15f, 1), _ => (620f, 430f, .12f, 0f, .25f, 4) };
            const int rate = 22050; float gap = sec * .55f; int n = (int)((sec + gap) * times * rate); var d = new float[n]; var rnd = new System.Random(look.Length); float ph = 0f; for (int i = 0; i < n; i++) { float t = i / (float)rate, u = t % (sec + gap); if (u > sec) continue; float k = u / sec, f = Mathf.Lerp(hz, end, k * k); ph += f / rate * 6.2832f; float env = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI), tr = trill > 0f ? .65f + .35f * Mathf.Sin(u * trill * 6.2832f) : 1f; d[i] = env * tr * ((Mathf.Sin(ph) + .5f * Mathf.Sin(ph * 2f) + .32f * Mathf.Sin(ph * 3f) + .18f * Mathf.Sin(ph * 5f)) * .2f * (1f - breath) + ((float)rnd.NextDouble() - .5f) * breath * .5f); }
            c = AudioClip.Create("agro_" + look, n, 1, rate, false); c.SetData(d, 0); return Voices[look] = c;
        }
    }

    /// <summary>Keeps the actors in step with the animals of the save, and the hired hands visible at their work.</summary>
    public sealed class AgroHerd : MonoBehaviour
    {
        private sealed class StaffEntry { public int Id; public ProceduralHumanoid Hum; public Vector3 Goal; public float Wait; }
        public readonly List<AgroAnimalActor> Actors = new List<AgroAnimalActor>(); private float _sync; private readonly List<StaffEntry> _staff = new List<StaffEntry>(8); private float _far;
        private static readonly string[] MaintenanceBuildings = { "workshop", "water_tank" };
        private static readonly string[] StorageBuildings = { "warehouse", "silo", "feed_store" };
        private static readonly List<string> PastureBuildingsScratch = new List<string>(16);

        public void Clear()
        {
            for (int i = 0; i < Actors.Count; i++) if (Actors[i] != null) Destroy(Actors[i].gameObject);
            Actors.Clear();
            for (int i = 0; i < _staff.Count; i++) if (_staff[i].Hum != null) Destroy(_staff[i].Hum.gameObject);
            _staff.Clear();
            _forks.Clear();
        }
        public AgroAnimalActor Actor(int uid)
        {
            for (int i = 0; i < Actors.Count; i++) if (Actors[i] != null && Actors[i].Data.uid == uid) return Actors[i];
            return null;
        }
        private bool HasActorData(AgroAnimal data)
        {
            for (int i = 0; i < Actors.Count; i++) if (Actors[i] != null && Actors[i].Data == data) return true;
            return false;
        }
        private bool HasStaffId(int uid)
        {
            for (int i = 0; i < _staff.Count; i++) if (_staff[i].Id == uid) return true;
            return false;
        }
        private static AgroWorker FindWorker(List<AgroWorker> workers, int uid)
        {
            for (int i = 0; i < workers.Count; i++) if (workers[i].uid == uid) return workers[i];
            return null;
        }
        private static bool Shown(AgroWorker w) { float h = Mathf.Repeat(AgroManager.Now, 24f); return h >= 7f && h < 18f && !(AgroManager.Now - w.At < 1.2f && w.Mover != 0); }

        private void Update()
        {
            AgroSave s = AgroManager.S; PlayerModeController m = PlayerModeController.Instance; if (s == null || m == null || !s.started) return; Vector3 p = m.ActiveWorldPosition;
            float ax = p.x - 180f, az = p.z - 10f; bool here = ax * ax + az * az < 120f * 120f;
            if (!here) { if (Actors.Count + _staff.Count > 0 && (_far += Time.deltaTime) > 8f) Clear(); return; } _far = 0f;
            if ((_sync -= Time.deltaTime) <= 0f)
            {
                _sync = .5f;
                for (int i = Actors.Count - 1; i >= 0; i--)
                {
                    if (Actors[i] == null || !s.animals.Contains(Actors[i].Data))
                    {
                        if (Actors[i] != null) Destroy(Actors[i].gameObject);
                        Actors.RemoveAt(i);
                    }
                }
                int made = 0;
                for (int i = 0; i < s.animals.Count; i++)
                {
                    if (Actors.Count >= 48 || made >= 3) break;
                    AgroAnimal a = s.animals[i];
                    if (HasActorData(a)) continue;
                    Actors.Add(AgroAnimalActor.Create(a, transform));
                    made++;
                }
                for (int i = 0; i < Actors.Count; i++) if (Actors[i] != null) Actors[i].Rename();
                for (int i = _staff.Count - 1; i >= 0; i--)
                {
                    StaffEntry st = _staff[i];
                    AgroWorker w = FindWorker(s.workers, st.Id);
                    if (w == null || !Shown(w))
                    {
                        if (st.Hum != null) Destroy(st.Hum.gameObject);
                        _forks.Remove(st.Id);
                        _staff.RemoveAt(i);
                    }
                }
                for (int i = 0; i < s.workers.Count; i++)
                {
                    AgroWorker w = s.workers[i];
                    if (!HasStaffId(w.uid) && Shown(w))
                    {
                        ProceduralHumanoid h = SimKit.Person("Worker_" + w.name, transform, w.uid, new Color(.25f, .38f, .3f));
                        if (h == null) break;
                        h.transform.position = new Vector3(172f + w.uid % 5 * 5f, -.05f, .5f);
                        _staff.Add(new StaffEntry { Id = w.uid, Hum = h, Goal = h.transform.position, Wait = 1f });
                        break;
                    }
                }
            }
            float dt = Time.deltaTime;
            int fc = Time.frameCount;
            for (int i = 0; i < Actors.Count; i++)
            {
                AgroAnimalActor a = Actors[i];
                if (a == null) continue;
                Vector3 ap = a.transform.position;
                float dx = p.x - ap.x, dz = p.z - ap.z;
                float dSq = dx * dx + dz * dz;
                if (dSq > 45f * 45f) { if ((fc + a.Data.uid) % 4 == 0) a.Tick(dt * 4f, Mathf.Sqrt(dSq), p); }
                else a.Tick(dt, Mathf.Sqrt(dSq), p);
            }
            Staff(dt);
        }

        // Farm hands work the straw with a real hay fork; between spots it travels upright in the right hand.
        private readonly Dictionary<int, Transform> _forks = new Dictionary<int, Transform>();

        private Transform Fork(ProceduralHumanoid h, int id)
        {
            if (_forks.TryGetValue(id, out Transform fork) && fork != null) return fork;
            return _forks[id] = AgroHands.Prop(HandTool.Fork, h.transform);
        }

        private void CarryFork(ProceduralHumanoid h, int id)
        {
            Transform t = h.transform, fork = Fork(h, id);
            Vector3 hand = t.position + t.right * .3f + t.forward * .1f + Vector3.up * .92f;
            fork.SetPositionAndRotation(hand, Quaternion.LookRotation(Vector3.up + t.forward * .12f, -t.forward));
            h.SetDualHandAction(true, default, hand, 0f, 1f, 0f, 0f, 0f);
            h.Grip?.Hold(false, HandHold.Rod(fork, Vector3.zero, Vector3.forward, .016f, .04f, 1));
        }

        private void WorkFork(ProceduralHumanoid h, int id)
        {
            Transform t = h.transform, fork = Fork(h, id);
            AgroHands.Reach(t, HandTool.Fork, Time.time * .55f + id * .37f, out Vector3 a, out Vector3 b, out float lean, out float drop);
            AgroHands.Place(HandTool.Fork, fork, a, b, t.forward, true);
            h.SetDualHandAction(true, a, b, 1f, 1f, lean, 14f, drop);
            AgroHands.Grasp(h.Grip, HandTool.Fork, fork, a, b);
        }

        private void Staff(float dt)
        {
            List<AgroWorker> workers = AgroManager.S.workers;
            for (int i = 0; i < _staff.Count; i++)
            {
                StaffEntry st = _staff[i];
                ProceduralHumanoid h = st.Hum;
                AgroWorker w = FindWorker(workers, st.Id);
                if (h == null || w == null) continue;
                Vector3 d = st.Goal - h.transform.position; d.y = 0f;
                if (d.sqrMagnitude > .4f * .4f)
                {
                    h.transform.rotation = Quaternion.RotateTowards(h.transform.rotation, Quaternion.LookRotation(d), 240f * dt);
                    h.transform.position += d.normalized * (1.35f * dt);
                    h.SetKneel(0f); h.SetLocomotion(1.35f, true, 0f); CarryFork(h, st.Id);
                }
                else
                {
                    h.SetLocomotion(0f, true, 0f); st.Wait -= dt; WorkFork(h, st.Id);
                    if (st.Wait <= 0f) { st.Goal = Spot(w); st.Wait = Random.Range(7f, 14f); }
                }
            }
        }

        /// <summary>Work places on the lanes in front of the buildings the role looks after.</summary>
        private static Vector3 Spot(AgroWorker w)
        {
            string picked;
            if (w.role == "caretaker" || w.role == "milker")
            {
                PastureBuildingsScratch.Clear();
                List<AgroBuilding> blds = AgroManager.S.buildings;
                for (int i = 0; i < blds.Count; i++)
                {
                    FarmBuildingDef def = AgroCatalog.Building(blds[i].def);
                    if (def.pastureL > 0f && def.z > 0f && def.z < 40f) PastureBuildingsScratch.Add(blds[i].def);
                }
                picked = PastureBuildingsScratch.Count > 0 ? PastureBuildingsScratch[Random.Range(0, PastureBuildingsScratch.Count)] : "warehouse";
            }
            else if (w.role == "maintenance")
            {
                picked = MaintenanceBuildings[Random.Range(0, MaintenanceBuildings.Length)];
            }
            else
            {
                picked = StorageBuildings[Random.Range(0, StorageBuildings.Length)];
            }
            FarmBuildingDef d = AgroCatalog.Building(picked);
            Vector3 p = AgroYard.Door(d);
            return new Vector3(p.x + Random.Range(-1.2f, 1.2f), -.05f, p.z);
        }
    }
}
