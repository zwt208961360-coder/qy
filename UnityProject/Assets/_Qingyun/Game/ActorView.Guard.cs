using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 法力团(非青云门派的随身防御): 身前一团凝聚的法力光球, 颜色随门派。
    /// 举防时停在防御法宝的判定位置(与随身剑同一几何: Def.Shield.C), 平时悬在左手边; 法力震(近身)时向目标炸开; 损毁时熄灭。
    /// </summary>
    public partial class ActorView
    {
        GameObject _orb, _orbCore; Material _orbMat, _orbCoreMat; float _orbPulse;

        void ManaOrbUpdate(Actor a, bool show, float dt)
        {
            if (!show) { if (_orb != null) _orb.SetActive(false); return; }
            if (_orb == null)
            {
                var c = U.Col(Sects.OrbColor(a));
                _orbMat = Mats.Glow(new Color(c.r, c.g, c.b, .55f), 1.6f);
                _orbCoreMat = Mats.Glow(new Color(Mathf.Lerp(c.r, 1, .6f), Mathf.Lerp(c.g, 1, .6f), Mathf.Lerp(c.b, 1, .6f), .9f), 2.4f);
                _orb = new GameObject("mana orb"); _orb.transform.SetParent(Root.transform.parent, false);
                var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(shell.GetComponent<UnityEngine.Collider>()); shell.transform.SetParent(_orb.transform, false);
                var r = shell.GetComponent<Renderer>(); r.sharedMaterial = _orbMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _orbCore = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(_orbCore.GetComponent<UnityEngine.Collider>()); _orbCore.transform.SetParent(_orb.transform, false); _orbCore.transform.localScale = Vector3.one * .45f;
                var rc = _orbCore.GetComponent<Renderer>(); rc.sharedMaterial = _orbCoreMat; rc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var fm = FabaoModels.Attach("mana_orb", _orb.transform, _orbMat, 1f, FabaoSkin.Follow.Alpha);      // 法宝精模: 流光法力壳 + 符环(缺失时仍用两层球)
                if (fm != null) { var sk = fm.GetComponent<FabaoSkin>(); sk.Tint = c; sk.Spin = new Vector3(0, 110, 0); r.enabled = false; rc.enabled = false; }
            }
            var sh = a.Def.Shield;
            if (sh.Broken) { _orb.SetActive(false); return; }
            _orb.SetActive(true); _orbPulse += dt * 5f;
            float pulse = 1 + Mathf.Sin(_orbPulse) * .06f;
            if (a.SlashT > 0 && a.SlashMax > 0)
            {
                // 法力震: 光球冲向目标方向并炸开
                float k = 1 - a.SlashT / a.SlashMax; Vector3 dir = U.V(a.SlashDir).normalized;
                _orb.transform.position = U.V(a.Chest) + dir * (.5f + k * 1.4f);
                _orb.transform.localScale = Vector3.one * (.5f + k * 1.6f);
                SetOrbAlpha(1 - k * .8f);
            }
            else if (a.ShieldUp)
            {
                _orb.transform.position = U.V(sh.C); _orb.transform.localScale = Vector3.one * 1.05f * pulse; SetOrbAlpha(.85f);
            }
            else
            {
                _orb.transform.position = Root.transform.TransformPoint(new Vector3(-.42f, 1.05f + Mathf.Sin(_orbPulse * .4f) * .05f, .28f));
                _orb.transform.localScale = Vector3.one * .26f * pulse; SetOrbAlpha(.7f);
            }
        }

        void SetOrbAlpha(float k)
        {
            if (_orbMat == null) return;
            if (_orbMat.HasProperty("_Color")) { var c = _orbMat.GetColor("_Color"); c.a = .55f * k; _orbMat.SetColor("_Color", c); }
            else { var c = _orbMat.color; c.a = .55f * k; _orbMat.color = c; }
        }

        void ManaOrbDestroy() { if (_orb != null) Object.Destroy(_orb); _orb = null; }
    }
}
