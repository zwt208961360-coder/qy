using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>羽灯幻化的鸟妖: 沿用妖禽低模, 换成半透明、自发光的幽蓝材质 + 身周一团柔光(虚幻之物)。</summary>
    public partial class ActorView
    {
        void FengyuSetup()
        {
            if (A == null || A.Kind != Sim.PhantomKind) return;
            var body = Mats.ToonAlpha(new Color(.38f, .68f, 1f, .42f), .9f);
            if (body.HasProperty("_Emission")) body.SetColor("_Emission", new Color(.12f, .32f, .7f));
            var glow = Mats.Glow(new Color(.55f, .88f, 1f, .7f), 1.6f, false);
            foreach (var r in _bodyRenders)
            {
                if (r == null) continue;
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                bool bright = r.name.Contains("eye") || r.name.Contains("feather");
                for (int i = 0; i < arr.Length; i++) arr[i] = bright ? glow : body;
                r.sharedMaterials = arr; _origMats[r] = arr;      // 神识"幽影"切换后恢复成幽蓝而不是原材质
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var halo = Prim.Make(PrimitiveType.Quad, _body.transform, Art.GlowTex(Art.SoftPuffTex, new Color(.3f, .6f, 1f, .35f)), new Vector3(0, 1.4f, 0), Vector3.one * 2.6f, "phantom glow");
            halo.AddComponent<Billboard>();
        }
    }
}
