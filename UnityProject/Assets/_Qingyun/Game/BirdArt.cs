using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>血羽妖禽: 纯程序低模。收束的躯干 + 颈 + 带钩喙与冠羽的头 + 两扇由多层羽刃组成的翼(会扇动) + 尾羽扇 + 蜷起的爪。朝向 +Z。</summary>
    public static class BirdArt
    {
        static Color Mul(Color c, float k) { return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1); }

        /// <summary>沿 dir 方向(世界水平面内, 以 +x 为翼展方向、-z 为后掠)排一束羽刃。</summary>
        static void Feather(Transform parent, Material mat, Vector3 root, Vector3 dir, float len, float width, Color c, string name)
        {
            dir.Normalize();
            var m = LP.Block(new Vector3(width, len, .028f), .22f, c);
            LP.Part(name, parent, m, mat, root + dir * (len * .5f), Quaternion.FromToRotation(Vector3.up, dir));
        }

        public static Transform[] Build(Transform body, Material mat, out Transform wingL, out Transform wingR)
        {
            var ember = new Color(.1f, .045f, .06f); var belly = new Color(.3f, .07f, .08f); var crimson = new Color(.78f, .11f, .13f); var bone = new Color(.92f, .74f, .34f); var dark = new Color(.09f, .05f, .06f);
            var root = new GameObject("birdRig").transform; root.SetParent(body, false); root.localScale = Vector3.one * 1.35f; root.localPosition = new Vector3(0, .35f, 0);
            // 躯干: 沿 +Z 的泪滴形
            var torso = LP.Lathe(new System.Collections.Generic.List<LP.Ring> {
                new LP.Ring(.03f, -.78f, dark), new LP.Ring(.15f, -.5f, ember), new LP.Ring(.29f, -.12f, ember), new LP.Ring(.34f, .16f, Mul(ember, 1.15f)),
                new LP.Ring(.3f, .42f, belly), new LP.Ring(.17f, .66f, belly), new LP.Ring(.08f, .78f, ember) }, 9, .03f, 5);
            LP.Part("torso", root, torso, mat, new Vector3(0, 1.1f, 0), Quaternion.Euler(90, 0, 0), new Vector3(1f, 1f, 1.05f));
            // 胸前绒羽(三层, 越往下越红)
            for (int i = 0; i < 3; i++) LP.Part("breast" + i, root, LP.Block(new Vector3(.3f - i * .05f, .16f, .2f), .5f, Color.Lerp(belly, crimson, i * .35f)), mat, new Vector3(0, 1.02f - i * .09f, .42f - i * .02f), Quaternion.Euler(-25 - i * 8, 0, 0));
            // 颈与头
            LP.Part("neck", root, LP.Lathe(new System.Collections.Generic.List<LP.Ring> { new LP.Ring(.15f, 0, ember), new LP.Ring(.11f, .3f, ember), new LP.Ring(.1f, .5f, Mul(ember, 1.2f)) }, 7), mat, new Vector3(0, 1.28f, .56f), Quaternion.Euler(38, 0, 0));
            var head = new GameObject("head").transform; head.SetParent(root, false); head.localPosition = new Vector3(0, 1.78f, .86f);
            LP.Part("skull", head, LP.Ball(ember, 10, 6), mat, Vector3.zero, null, new Vector3(.21f, .19f, .24f));
            LP.Part("brow", head, LP.Block(new Vector3(.26f, .05f, .18f), .8f, dark), mat, new Vector3(0, .08f, .1f), Quaternion.Euler(-12, 0, 0));
            // 带钩喙
            LP.Part("beakUp", head, LP.Block(new Vector3(.12f, .36f, .1f), .12f, bone), mat, new Vector3(0, -.01f, .3f), Quaternion.Euler(78, 0, 0));
            LP.Part("beakHook", head, LP.Block(new Vector3(.05f, .12f, .05f), .2f, Mul(bone, .9f)), mat, new Vector3(0, -.075f, .45f), Quaternion.Euler(150, 0, 0));
            LP.Part("beakLow", head, LP.Block(new Vector3(.09f, .27f, .06f), .2f, Mul(bone, .8f)), mat, new Vector3(0, -.06f, .26f), Quaternion.Euler(84, 0, 0));
            // 冠羽: 向后扫的三根
            for (int i = 0; i < 3; i++) LP.Part("crest" + i, head, LP.Block(new Vector3(.07f, .34f - i * .05f, .03f), .2f, Color.Lerp(crimson, ember, i * .3f)), mat, new Vector3((i - 1) * .06f, .2f, -.12f - i * .02f), Quaternion.Euler(-120 + i * 8, (i - 1) * 12, 0));
            // 眼: 发光
            var eye = Mats.Glow(new Color(1f, .62f, .1f), 1.6f);
            for (int s = -1; s <= 1; s += 2) Prim.Make(PrimitiveType.Sphere, head, eye, new Vector3(s * .12f, .04f, .14f), Vector3.one * .055f, "eye");
            // 翼
            wingL = Wing(root, mat, -1, ember, crimson, dark); wingR = Wing(root, mat, 1, ember, crimson, dark);
            // 尾羽扇
            for (int i = 0; i < 7; i++)
            {
                float a = (i - 3) * 13f * Mathf.Deg2Rad; var d = new Vector3(Mathf.Sin(a), -.18f, -Mathf.Cos(a));
                Feather(root, mat, new Vector3(0, 1.08f, -.68f), d, 1.05f - Mathf.Abs(i - 3) * .09f, .17f, Color.Lerp(ember, crimson, Mathf.Abs(i - 3) / 3f * .8f + .1f), "tail" + i);
            }
            // 腿爪(蜷起)
            for (int s = -1; s <= 1; s += 2)
            {
                LP.Part("thigh", root, LP.Block(new Vector3(.12f, .38f, .12f), .6f, bone), mat, new Vector3(s * .17f, .74f, .05f), Quaternion.Euler(-20, 0, s * 6));
                for (int c = 0; c < 3; c++) LP.Part("talon", root, LP.Block(new Vector3(.04f, .22f, .04f), .15f, Mul(bone, .75f)), mat, new Vector3(s * .17f + (c - 1) * .05f, .55f, .17f), Quaternion.Euler(70 - c * 6, (c - 1) * 14, 0));
            }
            return new[] { root };
        }

        static Transform Wing(Transform root, Material mat, int side, Color ember, Color crimson, Color dark)
        {
            var pivot = new GameObject(side < 0 ? "wingL" : "wingR").transform; pivot.SetParent(root, false); pivot.localPosition = new Vector3(side * .28f, 1.36f, .22f);
            // 臂骨
            LP.Part("arm", pivot, LP.Block(new Vector3(.12f, .8f, .1f), .6f, ember), mat, new Vector3(side * .4f, 0, -.02f), Quaternion.Euler(0, 0, -side * 90));
            LP.Part("wrist", pivot, LP.Ball(dark, 7, 4), mat, new Vector3(side * .82f, 0, -.04f), null, Vector3.one * .08f);
            // 覆羽(短, 深色)
            for (int i = 0; i < 6; i++)
            {
                float a = (-10 + i * 14) * Mathf.Deg2Rad; var d = new Vector3(side * Mathf.Cos(a), -.04f, -Mathf.Sin(a));
                Feather(pivot, mat, new Vector3(side * (.22f + i * .1f), 0, -.05f), d, .55f, .22f, Color.Lerp(ember, dark, .3f), "covert" + i);
            }
            // 飞羽(长, 末端渐红)
            for (int i = 0; i < 11; i++)
            {
                float a = (-24 + i * 9.5f) * Mathf.Deg2Rad; var d = new Vector3(side * Mathf.Cos(a), -.06f - i * .006f, -Mathf.Sin(a));
                float len = 1.9f - Mathf.Abs(i - 2.5f) * .1f - i * .03f; float k = i / 10f;
                Feather(pivot, mat, new Vector3(side * (.32f + i * .08f), 0, -.1f - i * .045f), d, len, .31f, Color.Lerp(ember, crimson, .35f + .55f * k), "primary" + i);
            }
            pivot.gameObject.AddComponent<BirdWing>().Side = side;
            return pivot;
        }
    }

    /// <summary>翼的慢速扇动(只在视觉上: 绕前后轴摆动)</summary>
    public class BirdWing : MonoBehaviour
    {
        public int Side = 1; float _ph;
        void Start() { _ph = Random.value * 6.28f; }
        void Update() { transform.localRotation = Quaternion.Euler(0, 0, Side * (Mathf.Sin(Time.time * 3.1f + _ph) * 20f + 8f)); }
    }
}
