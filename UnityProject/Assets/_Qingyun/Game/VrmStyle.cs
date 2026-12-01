using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>把 VRoid 导出的角色改成修仙味: 重上色(月白道袍/墨青腰封/素白交领)、去木屐换云靴、加发髻玉冠、玉佩与袖口金边。</summary>
    public static class VrmStyle
    {
        public struct Palette { public Color Robe, RobeShade, Sash, Collar, Boots, Trim, Jade; }
        public static Palette Daoist = new Palette
        {
            Robe = new Color(.86f, .91f, .93f), RobeShade = new Color(.52f, .66f, .72f), Sash = new Color(.08f, .26f, .3f),
            Collar = new Color(.12f, .4f, .42f), Boots = new Color(.09f, .1f, .13f), Trim = new Color(.86f, .7f, .32f), Jade = new Color(.45f, .95f, .75f)
        };

        static void Tint(Material m, Color c, Color shade)
        {
            m.SetTexture("_MainTex", Texture2D.whiteTexture); m.SetColor("_Color", c);
            m.SetTexture("_ShadeTex", Texture2D.whiteTexture); m.SetColor("_ShadeColor", shade);
        }

        static GameObject Add(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, float emit = 0f, string name = "ornament")
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var m = Mats.Toon(c, .25f, emit > 0 ? c * emit : (Color?)null, .3f); g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }

        public static void Apply(GameObject vrm, Palette p)
        {
            // 1. 重上色: CLOTH_02 = 袍身与袖, CLOTH_03 = 腰带, CLOTH_01 = 衣领内襟, Shoes = 木屐
            foreach (var r in vrm.GetComponentsInChildren<Renderer>())
                foreach (var m in r.sharedMaterials)
                {
                    string n = m.name;
                    if (n.Contains("CLOTH_02")) Tint(m, p.Robe, p.RobeShade);
                    else if (n.Contains("CLOTH_03")) Tint(m, p.Sash, p.Sash * .6f);
                    else if (n.Contains("CLOTH_01")) Tint(m, p.Collar, p.Collar * .6f);
                    else if (n.Contains("Shoes")) Tint(m, p.Boots, p.Boots * .6f);
                }
            var an = vrm.GetComponent<Animator>(); if (an == null) return;
            Transform B(HumanBodyBones b) { return an.GetBoneTransform(b); }
            // 2. 发髻 + 玉冠 + 簪
            var head = B(HumanBodyBones.Head);
            if (head != null)
            {
                var hair = new Color(.06f, .07f, .11f);
                Add(PrimitiveType.Sphere, head, new Vector3(0, .205f, -.045f), new Vector3(.1f, .11f, .1f), hair, 0f, "topknot");
                Add(PrimitiveType.Cylinder, head, new Vector3(0, .165f, -.04f), new Vector3(.085f, .018f, .085f), p.Trim, .25f, "guan");
                var pin = Add(PrimitiveType.Cylinder, head, new Vector3(0, .205f, -.045f), new Vector3(.012f, .085f, .012f), p.Trim, .3f, "pin"); pin.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            // 3. 腰间玉佩与剑穗
            var hips = B(HumanBodyBones.Hips); var spine = B(HumanBodyBones.Spine);
            if (hips != null)
            {
                Add(PrimitiveType.Cylinder, hips, new Vector3(-.17f, .02f, .09f), new Vector3(.05f, .008f, .05f), p.Jade, .5f, "jadePendant").transform.localRotation = Quaternion.Euler(90, 0, 0);
                Add(PrimitiveType.Cylinder, hips, new Vector3(-.17f, -.07f, .09f), new Vector3(.006f, .06f, .006f), p.Trim, .2f, "pendantCord");
            }
            // 4. 袖口金边
            foreach (var side in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm })
            {
                var t = B(side); if (t == null) continue;
                var hand = B(side == HumanBodyBones.LeftLowerArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Vector3 mid = hand != null ? t.InverseTransformPoint(Vector3.Lerp(t.position, hand.position, .72f)) : new Vector3(0, -.2f, 0);
                var cuff = Add(PrimitiveType.Cylinder, t, mid, new Vector3(.13f, .012f, .13f), p.Trim, .2f, "cuffTrim");
                if (hand != null) cuff.transform.up = (hand.position - t.position).normalized;
            }
        }
    }
}
