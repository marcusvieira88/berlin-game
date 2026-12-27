using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Shopping at the EDEKA: take drinks and snacks from the shelves into the basket, pay at Kasse 1, then drink or
    /// eat them anywhere ([G] drink/eat, [X] next item). Beer makes the view sway a little; water and Mate give
    /// you breath back. The empty bottle stays where you drank it, the way Berlin does it.
    /// </summary>
    public static class Groceries
    {
        public class Product
        {
            public string Id, Name, Verb, Line;
            public float Price, Beer, Stamina;
            public Color Color;
            public bool Bottle = true;
            public Characters.Humanoid.Prop Prop = Characters.Humanoid.Prop.Bottle;   // what your character holds while having it
            public bool Cafe;                                                           // sold over a café counter, not on the EDEKA shelves
        }

        public static readonly Product[] Products =
        {
            new Product { Id = "pils", Name = "Pils", Verb = "drink", Price = 0.89f, Beer = 1f, Color = new Color(0.12f, 0.45f, 0.18f),
                          Line = "Cold Pils. Bitter, fizzy, exactly right." },
            new Product { Id = "helles", Name = "Helles", Verb = "drink", Price = 1.09f, Beer = 1f, Color = new Color(0.55f, 0.35f, 0.12f),
                          Line = "A Helles. Soft and golden. Prost, Stralau." },
            new Product { Id = "weizen", Name = "Weißbier", Verb = "drink", Price = 1.29f, Beer = 1.2f, Color = new Color(0.62f, 0.4f, 0.1f),
                          Line = "Half a litre of Weißbier. Banana and clove. A bit much for a flood." },
            new Product { Id = "radler", Name = "Radler", Verb = "drink", Price = 0.99f, Beer = 0.5f, Color = new Color(0.9f, 0.8f, 0.2f),
                          Line = "Radler: half beer, half lemonade. Sensible. Ish." },
            new Product { Id = "mate", Name = "Mate", Verb = "drink", Price = 1.39f, Stamina = 60f, Color = new Color(0.95f, 0.55f, 0.1f),
                          Line = "Ice-cold Mate. The caffeine hits. You could run to Ostkreuz." },
            new Product { Id = "cola", Name = "Cola", Verb = "drink", Price = 0.99f, Stamina = 35f, Color = new Color(0.25f, 0.08f, 0.05f),
                          Line = "Cola. Sugar, bubbles, a burp. Better." },
            new Product { Id = "wasser", Name = "Wasser", Verb = "drink", Price = 0.39f, Stamina = 100f, Color = new Color(0.4f, 0.65f, 0.95f),
                          Line = "Still water. You were thirstier than you thought." },
            new Product { Id = "brezel", Name = "Brezel", Verb = "eat", Price = 0.79f, Stamina = 25f, Color = new Color(0.62f, 0.36f, 0.14f), Bottle = false, Prop = Characters.Humanoid.Prop.Food,
                          Line = "A warm Brezel from Schäfer's. Salt on your fingers." },
            new Product { Id = "chips", Name = "Chips", Verb = "eat", Price = 1.49f, Stamina = 15f, Color = new Color(0.95f, 0.75f, 0.15f), Bottle = false, Prop = Characters.Humanoid.Prop.Food,
                          Line = "Paprika chips. Loud crunching while the world ends." },
            // over the counter at Kap Frida and the Insel Cafe
            new Product { Id = "flatwhite", Name = "Flat White", Verb = "drink", Price = 3.90f, Stamina = 45f, Color = new Color(0.16f, 0.3f, 0.28f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.Cup, Line = "Flat White from Kap Frida. Velvet milk, strong coffee. Your hands stop shaking." },
            new Product { Id = "cappuccino", Name = "Cappuccino", Verb = "drink", Price = 3.60f, Stamina = 40f, Color = new Color(0.16f, 0.3f, 0.28f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.Cup, Line = "Cappuccino, cocoa on the foam. Warm, for a minute." },
            new Product { Id = "kuchen", Name = "Kuchen", Verb = "eat", Price = 4.20f, Stamina = 30f, Color = new Color(0.45f, 0.25f, 0.15f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.Food, Line = "A slice of chocolate cake. If this is the last cake, it was a good one." },
            new Product { Id = "kaffee", Name = "Kaffee", Verb = "drink", Price = 2.20f, Stamina = 35f, Color = new Color(0.85f, 0.55f, 0.35f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.Cup, Line = "Filterkaffee from the Insel Cafe. Hot, black, honest." },
            new Product { Id = "cay", Name = "Çay", Verb = "drink", Price = 1.20f, Stamina = 30f, Color = new Color(0.6f, 0.2f, 0.08f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.TeaGlass, Line = "Ayşe's çay in a tulip glass, two sugar cubes. Afiyet olsun." },
            new Product { Id = "pfannkuchen", Name = "Pfannkuchen", Verb = "eat", Price = 1.60f, Stamina = 30f, Color = new Color(0.85f, 0.6f, 0.3f), Bottle = false, Cafe = true,
                          Prop = Characters.Humanoid.Prop.Food, Line = "A Pfannkuchen with plum jam. Sugar all down your front." },
        };

        /// <summary>Bought over a café counter: straight into your bag, paid on the spot.</summary>
        public static void Buy(string id)
        {
            var p = Find(id); var gm = GameManager.I;
            if (p == null) return;
            if (BasketCount + BagCount >= 12) { gm?.Toast("Your hands are full. Drink something first."); return; }
            bag[p.Id] = InBag(p.Id) + 1;
            if (gm && gm.Player) Audio.Sfx.Play(Audio.Sfx.Beep, gm.Player.transform.position, 0.6f);
            gm?.Toast($"{p.Name}, {Euro(p.Price)}, paid. [G] to {p.Verb} it, here or on the way.", 4f);
        }

        public static Product Find(string id) => Products.FirstOrDefault(p => p.Id == id);

        static readonly Dictionary<string, int> basket = new Dictionary<string, int>();
        static readonly Dictionary<string, int> bag = new Dictionary<string, int>();
        static int selected;

        /// <summary>Beers so far, and how drunk the view looks right now (0..1, fades over a minute or two).</summary>
        public static int BeersDrunk { get; private set; }
        public static int Consumed { get; private set; }
        public static float Tipsy { get; private set; }
        public static int BasketCount => basket.Values.Sum();
        public static int BagCount => bag.Values.Sum();
        public static float BasketTotal => basket.Sum(kv => Find(kv.Key).Price * kv.Value);
        public static int InBag(string id) => bag.TryGetValue(id, out var n) ? n : 0;
        public static int InBasket(string id) => basket.TryGetValue(id, out var n) ? n : 0;

        /// <summary>Static state survives a scene reload: start each run with empty hands.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            basket.Clear(); bag.Clear(); selected = 0; BeersDrunk = 0; Consumed = 0; Tipsy = 0f;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoad;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoad;
        }

        static void OnLoad(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            basket.Clear(); bag.Clear(); selected = 0; BeersDrunk = 0; Consumed = 0; Tipsy = 0f;
        }

        public static void Take(Product p)
        {
            var gm = GameManager.I;
            if (BasketCount + BagCount >= 12) { gm?.Toast("Your hands are full. Pay, drink something, or both."); return; }
            basket[p.Id] = InBasket(p.Id) + 1;
            gm?.Toast($"In the basket: {p.Name} · {Euro(p.Price)}. Pay at Kasse 1 (basket {Euro(BasketTotal)}).");
            if (gm && gm.Player) Audio.Sfx.Play(Audio.Sfx.Pickup, gm.Player.transform.position, 0.5f);
        }

        public static void Pay()
        {
            var gm = GameManager.I;
            if (BasketCount == 0) return;
            float total = BasketTotal;
            int n = BasketCount;
            foreach (var kv in basket) bag[kv.Key] = InBag(kv.Key) + kv.Value;
            basket.Clear();
            if (gm && gm.Player) Audio.Sfx.Play(Audio.Sfx.Beep, gm.Player.transform.position, 0.8f);
            gm?.Toast($"Beep, beep. {n} item{(n > 1 ? "s" : "")}, {Euro(total)}, paid by card. Frau Krause: \"Bon? Nee? Schönen Tag noch.\"", 4.5f);
            gm?.Toast("[G] drink or eat it anywhere · [X] next item", 4.5f);
        }

        /// <summary>Walking out with an unpaid basket: nobody is going to chase you today.</summary>
        public static void WalkedOut()
        {
            if (BasketCount == 0) return;
            foreach (var kv in basket) bag[kv.Key] = InBag(kv.Key) + kv.Value;
            basket.Clear();
            GameManager.I?.Toast("Frau Hoffmann, behind you: \"Hallo! Bezahlen!\" ...then she waves it off. \"Ach. Letzter Tag. Prost.\"", 4.5f);
        }

        public static List<Product> Owned => Products.Where(p => InBag(p.Id) > 0).ToList();

        public static Product Selected
        {
            get
            {
                var o = Owned;
                if (o.Count == 0) return null;
                selected = ((selected % o.Count) + o.Count) % o.Count;
                return o[selected];
            }
        }

        public static void Next() { selected++; var s = Selected; if (s != null) GameManager.I?.Toast($"In your hand: {s.Name} ({InBag(s.Id)})", 1.5f); }

        public static bool Consume()
        {
            var gm = GameManager.I;
            var p = Selected;
            if (p == null)
            {
                if (BasketCount > 0) gm?.Toast("Pay at the Kasse first. Frau Krause is watching you.");
                return false;
            }
            bag[p.Id] = InBag(p.Id) - 1;
            if (bag[p.Id] <= 0) bag.Remove(p.Id);
            Consumed++;
            if (p.Beer > 0)
            {
                BeersDrunk++;
                Tipsy = Mathf.Clamp01(Tipsy + 0.22f * p.Beer);
            }
            var pc = gm ? gm.Player : null;
            if (p.Stamina > 0 && pc) pc.AddStamina(p.Stamina);
            string extra = p.Beer > 0 && BeersDrunk == 3 ? " The street is starting to move a little." :
                           p.Beer > 0 && BeersDrunk >= 5 ? $" Beer number {BeersDrunk}. Avgu would roll their eyes." : "";
            gm?.Toast(p.Line + extra, 3.5f);
            if (pc)
            {
                // your character really has it: the bottle, cup or snack goes up to the mouth; with a beer your partner
                // raises one too if standing close by
                if (pc.Model != null) pc.Model.Drink(p.Prop, p.Color);
                var comp = gm.Companion;
                if (p.Beer > 0 && comp != null && comp.Body != null && (comp.transform.position - pc.transform.position).sqrMagnitude < 25f)
                    comp.Body.Drink(Characters.Humanoid.Prop.Bottle, p.Color, 3f);
                Audio.Sfx.Play(p.Bottle || p.Prop != Characters.Humanoid.Prop.Food ? Gulp : Crunch, pc.transform.position, 0.8f);
                if (p.Bottle) DropBottle(pc.transform, p);
            }
            return true;
        }

        public static void Tick(float dt) => Tipsy = Mathf.Max(0f, Tipsy - dt / 120f);

        static void DropBottle(Transform player, Product p)
        {
            var go = new GameObject("Empty bottle (" + p.Name + ")");
            var pos = player.position + player.right * 0.35f + player.forward * 0.3f;
            if (Physics.Raycast(pos + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            go.transform.position = pos;
            var mb = new World.MeshBuilder();
            var glass = World.Mats.Colored(p.Color, 0.85f);
            mb.Box(glass, new Vector3(-0.035f, 0, -0.035f), new Vector3(0.035f, 0.18f, 0.035f));
            mb.Box(glass, new Vector3(-0.015f, 0.18f, -0.015f), new Vector3(0.015f, 0.26f, 0.015f));
            mb.Build("Bottle", go.transform, false);
            bottles.Add(go);
            if (bottles.Count > 30) { if (bottles[0]) Object.Destroy(bottles[0]); bottles.RemoveAt(0); }
        }
        static readonly List<GameObject> bottles = new List<GameObject>();

        public static IEnumerable<string> HudLines()
        {
            foreach (var p in Products)
            {
                int n = InBag(p.Id);
                if (n > 0) yield return $"{(Selected == p ? "▶ " : "")}{p.Name} ×{n}";
            }
            if (BasketCount > 0) yield return $"basket: {BasketCount} item{(BasketCount > 1 ? "s" : "")}, {Euro(BasketTotal)} (pay at Kasse 1)";
        }

        public static string Euro(float v) => v.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " €";

        static AudioClip gulp, crunch;
        static AudioClip Gulp => gulp ??= MakeClip("gulp", 0.9f, t =>
        {
            float k = (t * 3.3f) % 1f;                                    // three swallows
            return Mathf.Sin(2 * Mathf.PI * (180f - 120f * k) * t) * Mathf.Exp(-k * 7f) * 0.35f * (t < 0.9f ? 1 : 0);
        });
        static AudioClip Crunch => crunch ??= MakeClip("crunch", 0.7f, t =>
        {
            float k = (t * 5f) % 1f;
            return (Random.value * 2 - 1) * Mathf.Exp(-k * 14f) * 0.4f;
        });

        static AudioClip MakeClip(string name, float len, System.Func<float, float> f)
        {
            int rate = 44100, n = (int)(len * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)rate);
            var c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
