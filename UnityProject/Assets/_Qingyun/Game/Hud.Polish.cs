using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>剧情呈现小件: 章节标题卡(水墨横幅 + 金线)、对白底部渐暗(提高字幕可读性)。全部 IMGUI 贴图, 每帧几次 DrawTexture。</summary>
    public partial class Hud
    {
        static Texture2D _vGrad, _hGrad;
        /// <summary>竖向渐变: 下实上虚(对白底部压暗)。</summary>
        static Texture2D VGrad
        {
            get
            {
                if (_vGrad != null) return _vGrad;
                var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < 64; y++) { float v = y / 63f; float a = 1 - v; a = a * a * (3 - 2 * a); t.SetPixel(0, y, new Color(1, 1, 1, a)); }
                t.Apply(); _vGrad = t; return t;
            }
        }
        /// <summary>横向渐变: 中间实两端虚(标题横幅的墨带)。</summary>
        static Texture2D HGrad
        {
            get
            {
                if (_hGrad != null) return _hGrad;
                var t = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                for (int x = 0; x < 128; x++) { float u = Mathf.Abs(x / 127f - .5f) * 2; float a = 1 - Mathf.SmoothStep(.35f, 1f, u); t.SetPixel(x, 0, new Color(1, 1, 1, a)); }
                t.Apply(); _hGrad = t; return t;
            }
        }
        static void Tex(Rect r, Texture2D t, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); GUI.color = o; }

        /// <summary>章节/事件标题卡: 横向墨带 + 上下金线(两端淡出) + 大字。a = 整体透明度。</summary>
        void DrawTitleCard(float W0, float H0, float s, string text, float a, bool glow)
        {
            float cy = H0 * .22f + 45, bh = 118 * s, bw = Mathf.Min(W0, 1100 * s);
            var band = new Rect(W0 * .5f - bw * .5f, cy - bh * .5f, bw, bh);
            Tex(band, HGrad, new Color(.02f, .025f, .035f, .62f * a));
            var gold = glow ? new Color(.95f, .76f, .36f, .85f * a) : new Color(.7f, .82f, .92f, .7f * a);
            float lw = bw * .78f;
            Tex(new Rect(W0 * .5f - lw * .5f, band.y + 8 * s, lw, Mathf.Max(1, 1.5f * s)), HGrad, gold);
            Tex(new Rect(W0 * .5f - lw * .5f, band.yMax - 8 * s, lw, Mathf.Max(1, 1.5f * s)), HGrad, gold);
            var st = Sized(_big, Mathf.RoundToInt(Mathf.Clamp(52 * s, 34, 84)), false);
            Text(new Rect(0, cy - 45 * s, W0, 90 * s), text, st, glow ? new Color(1f, .88f, .45f, a) : new Color(.9f, .95f, 1f, a), TextAnchor.MiddleCenter);
        }

        /// <summary>对白时屏幕下方渐暗, 字幕框落在暗处更易读; 不盖住画面中上部。</summary>
        void DrawDialogueShade(float W0, float H0, float s)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            float h = 300 * s; Tex(new Rect(0, H0 - h, W0, h), VGrad, new Color(0, 0, 0, .55f));
        }
    }
}
