using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>TownKit 的非殿屋类: 城墙/城门/角楼/宝塔/牌坊/桥/井/摊/树/佛像/心灯/香炉/灵塔/瓦砾, 以及倒塌与受击特效。</summary>
    public static partial class TownKit
    {
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        /// <summary>BoxCol(世界 Core) → 建筑局部 Unity 坐标。</summary>
        static void BoxLocal(Structure s, BoxCol b, out Vector3 center, out Quaternion rot, out Vector3 size)
        {
            float dx = b.X - s.X, dz = b.Z - s.Z, cy = Mathf.Cos(s.Yaw), sy = Mathf.Sin(s.Yaw);
            float lx = dx * cy - dz * sy, lz = dx * sy + dz * cy;
            center = new Vector3(lx, (b.Y0 + b.Y1) * .5f, -lz); rot = Quaternion.Euler(0, -(b.Yaw - s.Yaw) * Mathf.Rad2Deg, 0); size = new Vector3(b.HW * 2, b.Y1 - b.Y0, b.HD * 2);
        }

        static void BoxesKind(Ctx c, Color col)
        {
            int i = 0; foreach (var b in c.S.Boxes) { Vector3 p; Quaternion r; Vector3 sz; BoxLocal(c.S, b, out p, out r, out sz); c.K.Box(p, sz, Mul(col, i++ % 2 == 0 ? 1f : .9f), r); }
        }

        // ================================================================ 墙
        static Vector3 OutwardLocal(Ctx c)
        {
            var s = c.S; float cx = 0, cz = c.Temple ? -5 : 0; float dx = s.X - cx, dz = s.Z - cz, cy = Mathf.Cos(s.Yaw), sy = Mathf.Sin(s.Yaw);
            return new Vector3(dx * cy - dz * sy, 0, -(dx * sy + dz * cy));
        }
        static void WallKind(Ctx c)
        {
            var s = c.S; var k = c.K; bool alongX = s.W >= s.D; float len = alongX ? s.W : s.D, th = alongX ? s.D : s.W, H = s.H;
            var rot = alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0);
            Vector3 o = Quaternion.Inverse(rot) * OutwardLocal(c); float outS = o.z >= 0 ? 1 : -1;
            k.Push(Vector3.zero, rot);
            if (th < 2.2f)
            {   // 院墙: 朱墙(寺)/粉墙(城) + 瓦帽
                Color wall = c.Temple ? TRed : c.Pick(WallsWhite), cap = c.Temple ? TRoof : c.Pick(RoofsTown);
                var wc = new KitMesh.WallCols { Wall = wall, Plinth = c.Temple ? TPlinth : Plinth0, Beam = c.Temple ? Cl(.7f, .6f, .35f) : Mul(wall, .9f), Frame = FrameWood, PlinthH = .6f, BeamH = .25f };
                var ops = new List<KitMesh.Opening>(); List<Vector3> holes = null;
                if (c.Dmg) { float u = c.F(-len * .3f, len * .3f), w = c.F(2f, 4f); ops.Add(new KitMesh.Opening(u, w, c.F(.6f, 1.6f), H, 3)); holes = new List<Vector3> { new Vector3(u, 0, w * .6f) }; }
                k.Wall(-len * .5f, len * .5f, 0, H - .45f, th, ops, wc, c.R);
                k.Roof(new Vector3(0, H - .45f, 0), len * .5f + .1f, th * .5f + .4f, .55f, RoofStyle.Gable, cap, Ridge0, Under0, 0, holes);
                if (c.Dmg) Scatter(c, len * .5f, th + 1.5f, 10, wall, .25f, len * .5f, th * .5f + .2f);
            }
            else
            {   // 城墙: 收分的砖墙 + 外侧垛口 + 内侧女墙
                float baseY = 99; foreach (var b in s.Boxes) baseY = Mathf.Min(baseY, b.Y0); if (baseY > 50) baseY = 0;
                if (baseY > .5f)
                {   // 水门: 下面是过水门洞 + 木栅
                    k.Box(new Vector3(0, (baseY + H) * .5f, 0), new Vector3(len, H - baseY, th), Brick);
                    for (int q = 0; q < 9; q++) { float a = Mathf.PI * q / 8f; k.Box(new Vector3(Mathf.Cos(a) * len * .46f, baseY - .2f + Mathf.Sin(a) * .7f, 0), new Vector3(.6f, .4f, th + .06f), Mul(Brick, .8f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90)); }
                    for (int q = 0; q < 10; q++) k.Box(new Vector3(-len * .45f + q * len * .1f, baseY * .5f - .3f, 0), new Vector3(.14f, baseY + .6f, .14f), WoodD);
                    k.Box(new Vector3(0, baseY * .6f, 0), new Vector3(len, .14f, .14f), WoodD);
                    k.Box(new Vector3(0, H + .04f, 0), new Vector3(len, .08f, th - .65f), Cl(.44f, .43f, .42f));
                    float zo2 = outS * (th * .5f - .3f - .24f); int nm2 = Mathf.Max(1, Mathf.RoundToInt(len / 1.7f));
                    for (int i = 0; i < nm2; i++) k.Box(new Vector3(-len * .5f + (i + .5f) * len / nm2, H + .6f, zo2), new Vector3(len / nm2 - .55f, 1.2f, .48f), Brick);
                    k.Box(new Vector3(0, H + .3f, -zo2), new Vector3(len, .6f, .3f), Brick);
                    k.Pop(); return;
                }
                int nseg = Mathf.Max(1, Mathf.RoundToInt(len / 4f)); float sl = len / nseg; int notch = c.Dmg ? c.R.Next(nseg) : -1;
                for (int i = 0; i < nseg; i++)
                {
                    float x = -len * .5f + (i + .5f) * sl, h = i == notch ? H - c.F(2.5f, 4f) : H; var col = Mul(Brick, .92f + (float)c.RV.NextDouble() * .12f);
                    k.BoxT(new Vector3(x, 0, 0), sl * .5f + .01f, th * .5f, sl * .5f + .01f, th * .5f - .3f, h, col);
                    if (i == notch) for (int q = 0; q < 6; q++) k.Box(new Vector3(x + c.F(-sl * .4f, sl * .4f), h + c.F(-.2f, .3f), c.F(-th * .3f, th * .3f)), Vector3.one * c.F(.4f, .9f), Mul(Brick, .8f), Quaternion.Euler(c.F(0, 40), c.F(0, 90), 0));
                }
                for (int i = 1; i <= Mathf.FloorToInt(H / 1.8f); i++) for (int side = -1; side <= 1; side += 2) { float y = i * 1.8f, z = side * (th * .5f - .3f * y / H + .01f); k.Box(new Vector3(0, y, z), new Vector3(len, .1f, .05f), Mul(Brick, .78f)); }
                k.Box(new Vector3(0, H + .04f, 0), new Vector3(len, .08f, th - .65f), Cl(.44f, .43f, .42f));
                int nm = Mathf.Max(1, Mathf.RoundToInt(len / 1.7f)); float zo = outS * (th * .5f - .3f - .24f), zi = -outS * (th * .5f - .3f - .16f);
                for (int i = 0; i < nm; i++)
                {
                    float x = -len * .5f + (i + .5f) * len / nm; if (notch >= 0 && Mathf.Abs(x - (-len * .5f + (notch + .5f) * sl)) < sl * .6f) continue; if (c.Dmg && c.R.Next(4) == 0) continue;
                    k.Box(new Vector3(x, H + .6f, zo), new Vector3(len / nm - .55f, 1.2f, .48f), Brick);
                }
                k.Box(new Vector3(0, H + .3f, zo), new Vector3(len, .6f, .48f), Brick);
                k.Box(new Vector3(0, H + .3f, zi), new Vector3(len, .6f, .3f), Mul(Brick, 1.05f));
                if (c.Dmg) for (int side = -1; side <= 1; side += 2) for (int q = 0; q < 8; q++) k.Box(new Vector3(c.F(-len * .5f, len * .5f), c.F(.1f, .5f), side * (th * .5f + c.F(.3f, 2f))), Vector3.one * c.F(.4f, 1f), Mul(Brick, .8f), Quaternion.Euler(c.F(0, 30), c.F(0, 90), c.F(0, 30)));
            }
            k.Pop();
        }

        static void ScreenWall(Ctx c)
        {
            var s = c.S; var k = c.K; bool alongX = s.W >= s.D; float len = alongX ? s.W : s.D, th = alongX ? s.D : s.W, H = s.H;
            k.Push(Vector3.zero, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0));
            k.BoxT(Vector3.zero, len * .5f + .2f, th * .5f + .2f, len * .5f, th * .5f, .7f, Plinth0);
            k.Box(new Vector3(0, .7f + (H - 1.3f) * .5f, 0), new Vector3(len, H - 1.3f, th), Brick);
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(new Vector3(0, H * .5f, sd * (th * .5f + .02f)), new Vector3(len * .5f, H * .42f, .04f), Cl(.6f, .2f, .14f)); k.Disc(new Vector3(0, H * .5f, sd * (th * .5f + .05f)), H * .14f, H * .14f, .04f, Gold, 12); }
            k.Roof(new Vector3(0, H - .6f, 0), len * .5f + .3f, th * .5f + .5f, .6f, RoofStyle.HipGable, c.Pick(RoofsTown), Ridge0, Under0, .3f);
            k.Pop();
        }

        static void Compound(Ctx c)
        {
            var k = c.K; Color wall = c.Temple ? TRed : c.S.Kind == StructureKind.Yamen ? Cl(.55f, .2f, .15f) : c.Pick(WallsWhite), cap = c.Temple ? TRoof : c.Pick(RoofsTown);
            foreach (var b in c.S.Boxes)
            {
                Vector3 p; Quaternion r; Vector3 sz; BoxLocal(c.S, b, out p, out r, out sz);
                bool alongX = sz.x >= sz.z; float len = alongX ? sz.x : sz.z, th = alongX ? sz.z : sz.x;
                k.Push(new Vector3(p.x, p.y - sz.y * .5f, p.z), r * (alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0)));
                k.Box(new Vector3(0, .3f, 0), new Vector3(len + .06f, .6f, th + .06f), Plinth0);
                k.Box(new Vector3(0, .6f + (sz.y - .6f - .4f) * .5f, 0), new Vector3(len, sz.y - 1f, th), wall);
                k.Roof(new Vector3(0, sz.y - .4f, 0), len * .5f + .15f, th * .5f + .4f, Mathf.Min(1.2f, .4f + th * .3f), RoofStyle.Gable, cap, Ridge0, Under0, 0);
                k.Pop();
            }
        }

        // ================================================================ 城门 / 角楼
        static string GateTitle(Ctx c)
        {
            string t; if (Plaques.TryGetValue(c.S.Name ?? "", out t)) return t;
            if (IsCjk(c.S.Name) && c.S.Name.Contains("门") && !Generic.Contains(c.S.Name)) return c.S.Name;
            var s = c.S; if (Mathf.Abs(s.Z) >= Mathf.Abs(s.X)) return s.Z > 0 ? "南门" : "北门"; return s.X > 0 ? "东门" : "西门";
        }
        static void GateKind(Ctx c)
        {
            var s = c.S; var k = c.K;
            if (LiftedKind(c)) return;
            bool city = !c.Temple && (s.H >= 7.5f || (s.Name ?? "").Contains("城"));
            if (!city)
            {
                var sp = StyleFor(c);
                if (!c.Temple) { sp.Wall = c.Pick(WallsWhite); sp.Plinth = Plinth0; sp.Roof = c.Pick(RoofsTown); sp.Brackets = false; sp.Upturn = .5f; sp.Plaque = null; sp.Lanterns = true; }
                Hall(c, sp); Extras(c, sp); return;
            }
            float topY;
            if (s.Hollow)
            {
                var sp = StyleFor(c); sp.Wall = Brick; sp.Plinth = Mul(Brick, .85f); sp.Beam = Mul(Brick, .92f); sp.Frame = Cl(.3f, .3f, .32f); sp.Columns = false; sp.Brackets = false; sp.Plaque = null; sp.Lanterns = false; sp.Lit = 0; sp.NoRoof = true; sp.Floor = FloorStone;
                Hall(c, sp); topY = sp.H;
                k.Box(new Vector3(0, topY + .15f, 0), new Vector3(sp.W + .4f, .3f, sp.D + .4f), Cl(.44f, .43f, .42f));
                topY += .3f;
                float doorH = Mathf.Min(2.8f, sp.H - .4f);
                Plaque(c, GateTitle(c), new Vector3(0, Mathf.Min(doorH + 1.4f, sp.H - .9f), -(sp.D * .5f + .14f)), 2.2f, .9f, Quaternion.identity);
                GateTower(c, topY, sp.W, sp.D, null);
                return;
            }
            topY = 0; float front = 0, xmin = 0, xmax = 0;
            foreach (var b in s.Boxes)
            {
                Vector3 p; Quaternion r; Vector3 sz; BoxLocal(s, b, out p, out r, out sz);
                k.Push(new Vector3(p.x, p.y - sz.y * .5f, p.z), r);
                bool low = b.Y0 < .5f; float inset = low ? .3f : 0;
                k.BoxT(Vector3.zero, sz.x * .5f, sz.z * .5f, sz.x * .5f - inset, sz.z * .5f - inset, sz.y, Mul(Brick, c.FV(.92f, 1.05f)));
                k.Pop();
                topY = Mathf.Max(topY, b.Y1); front = Mathf.Min(front, p.z - sz.z * .5f); xmin = Mathf.Min(xmin, p.x - sz.x * .5f); xmax = Mathf.Max(xmax, p.x + sz.x * .5f);
            }
            float W = Mathf.Max(s.W, xmax - xmin), D = s.D;
            k.Box(new Vector3(0, topY + .1f, 0), new Vector3(W, .2f, D), Cl(.44f, .43f, .42f));
            Plaque(c, GateTitle(c), new Vector3(0, topY - 1.4f, front - .12f), 2.4f, 1f, Quaternion.identity);
            GateTower(c, topY + .2f, W, D, null);
            for (int sd = -1; sd <= 1; sd += 2) Lantern(c, new Vector3(sd * 4.6f, topY - 3.5f, front - .5f), 1.1f, c.R.Next(3) > 0);
        }

        /// <summary>
        /// 墩台 + 台上空壳楼(TownPlan 的城门/角楼/鼓楼): 底部 Y0≈0 的盒子是墩台/门墩, 它们的最高顶 L 是台面; 台上最高的盒子是空壳的屋顶盒
        /// (半宽 = 楼半宽 + .4, Y0 = L + 檐高), 由此反推空壳尺寸, 用 Hall 画在台上。
        /// </summary>
        static bool LiftedKind(Ctx c)
        {
            var s = c.S; var k = c.K; if (s.Hollow || s.Boxes.Count < 6) return false;
            float L = 0; foreach (var b in s.Boxes) if (b.Y0 < .5f) L = Mathf.Max(L, b.Y1);
            if (L < 2) return false;
            bool found = false; BoxCol roof = default(BoxCol);
            foreach (var b in s.Boxes) if (b.Y0 > L + 1.5f && (!found || b.HW * b.HD > roof.HW * roof.HD)) { roof = b; found = true; }
            if (!found) return false;
            var sh = StyleFor(c); sh.Closed = false; sh.W = Mathf.Max(3f, (roof.HW - .4f) * 2); sh.D = Mathf.Max(3f, (roof.HD - .4f) * 2); sh.H = roof.Y0 - L; sh.RoofH = roof.Y1 - roof.Y0; sh.Floors = 1;
            sh.DoorW = Mathf.Min(s.DoorW, 2.4f); sh.Back = s.BackDoor; sh.MasonryBase = false;
            sh.Wall = Cl(.55f, .17f, .12f); sh.Col = TCol; sh.Frame = TFrame; sh.Beam = TBeam; sh.Plinth = TPlinth; sh.Roof = c.Temple ? TRoof : Cl(.2f, .23f, .26f); sh.RS = RoofStyle.HipGable; sh.Upturn = .85f;
            sh.Columns = true; sh.Brackets = true; sh.Lanterns = true; sh.Lit = .3f; sh.Overhang = 1.1f; sh.Gable = TFrame; sh.PlaqueUnderEave = true;
            sh.Plaque = s.Kind == StructureKind.BellTower ? (IsCjk(Short(s.Name)) ? Short(s.Name) : "鼓楼") : s.Kind == StructureKind.Gate ? GateTitle(c) : null;
            // 墩台/门墩/门楣
            float front = 0, back = 0, lintelY = L;
            foreach (var b in s.Boxes)
            {
                if (b.Y1 > L + .01f) continue; Vector3 p; Quaternion r; Vector3 sz; BoxLocal(s, b, out p, out r, out sz);
                k.Push(new Vector3(p.x, b.Y0, p.z), r);
                if (b.Y0 < .5f)
                {
                    k.BoxT(Vector3.zero, sz.x * .5f, sz.z * .5f, sz.x * .5f - .2f, sz.z * .5f - .2f, sz.y, Mul(Brick, c.FV(.95f, 1.05f)));
                    // 砖缝线: 只画在墩台自己的两面上, 跟着收分(墩台上窄下宽)贴面 —— 原先按整座门宽横拉一条, 横穿门洞、又从收分的墙面里戳出来, 看着像门后一道道横杠
                    for (int i = 1; i * 1.8f < sz.y - .3f; i++)
                    {
                        float y = i * 1.8f, tin = .2f * y / sz.y;
                        for (int sd = -1; sd <= 1; sd += 2) k.Box(new Vector3(0, y, sd * (sz.z * .5f - tin + .02f)), new Vector3(sz.x - 2 * tin, .1f, .05f), Mul(Brick, .78f));
                    }
                }
                else { k.Box(new Vector3(0, sz.y * .5f, 0), sz, Mul(Brick, .95f)); lintelY = Mathf.Min(lintelY, b.Y0); for (int q = 0; q < 9; q++) { float a = Mathf.PI * q / 8f; k.Box(new Vector3(Mathf.Cos(a) * sz.x * .48f, -.15f + Mathf.Sin(a) * .5f, 0), new Vector3(.5f, .35f, sz.z + .06f), Mul(Brick, .8f), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90)); } }
                k.Pop();
                front = Mathf.Min(front, p.z - sz.z * .5f); back = Mathf.Max(back, p.z + sz.z * .5f);
            }
            k.Box(new Vector3(0, L + .05f, 0), new Vector3(s.W, .1f, s.D), Cl(.44f, .43f, .42f));
            // 台顶垛口(空壳之外的边)
            float hw = s.W * .5f, hd = s.D * .5f; int nm = Mathf.Max(2, Mathf.RoundToInt(s.W / 1.7f));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                if (hd - .25f > sh.D * .5f + .3f) for (int i = 0; i < nm; i++) { if (c.Dmg && c.R.Next(4) == 0) continue; k.Box(new Vector3(-hw + (i + .5f) * s.W / nm, L + .6f, sd * (hd - .25f)), new Vector3(s.W / nm - .5f, 1.1f, .5f), Brick); }
                if (hw - .25f > sh.W * .5f + .3f) for (int i = 0; i < nm; i++) k.Box(new Vector3(sd * (hw - .25f), L + .6f, -hd + (i + .5f) * s.D / nm), new Vector3(.5f, 1.1f, s.D / nm - .5f), Brick);
            }
            // 门洞两面的石匾
            if (s.Kind == StructureKind.Gate && lintelY < L)
            {
                string t = GateTitle(c); float py = (lintelY + L) * .5f;
                Plaque(c, t, new Vector3(0, py, front - .12f), 2.4f, Mathf.Min(1f, (L - lintelY) * .6f), Quaternion.identity);
                Plaque(c, t, new Vector3(0, py, back + .12f), 2.4f, Mathf.Min(1f, (L - lintelY) * .6f), Quaternion.Euler(0, 180, 0));
                for (int sd = -1; sd <= 1; sd += 2) Lantern(c, new Vector3(sd * 4.8f, lintelY - .6f, front - .5f), 1.1f, c.R.Next(3) > 0);
            }
            if (s.Kind == StructureKind.BellTower) for (int sd = -1; sd <= 1; sd += 2) Lantern(c, new Vector3(sd * 3.2f, lintelY - .5f, front - .5f), 1f, true);
            k.Push(new Vector3(0, L + .1f, 0), Quaternion.identity); Hall(c, sh); Furnish(c, sh); k.Pop();
            return true;
        }

        /// <summary>城楼/角楼: 台顶垛口 + 一座朱柱木楼 + 重檐歇山顶。</summary>
        static void GateTower(Ctx c, float y0, float W, float D, string title)
        {
            var k = c.K; float hw = W * .5f, hd = D * .5f;
            int nm = Mathf.Max(2, Mathf.RoundToInt(W / 1.7f));
            for (int sd = -1; sd <= 1; sd += 2)
            {
                for (int i = 0; i < nm; i++) { if (c.Dmg && c.R.Next(4) == 0) continue; float x = -hw + (i + .5f) * W / nm; k.Box(new Vector3(x, y0 + .55f, sd * (hd - .25f)), new Vector3(W / nm - .5f, 1.1f, .5f), Brick); }
                k.Box(new Vector3(0, y0 + .25f, sd * (hd - .25f)), new Vector3(W, .5f, .5f), Brick);
            }
            float tw = Mathf.Max(3f, W * .36f), td = Mathf.Max(2.4f, Mathf.Min(D * .36f, tw * .8f)), th = 3.4f;
            Color red = Cl(.55f, .17f, .12f);
            k.Box(new Vector3(0, y0 + .1f, 0), new Vector3(tw * 2 + 1f, .2f, td * 2 + 1f), Cl(.42f, .4f, .38f));
            var wc = new KitMesh.WallCols { Wall = red, Plinth = Mul(red, .85f), Beam = TBeam, Frame = TFrame, PlinthH = .7f, BeamH = .35f };
            var ops = new List<KitMesh.Opening>(); int nw = Mathf.Max(1, Mathf.RoundToInt(tw / 1.8f)); for (int i = 0; i < nw; i++) ops.Add(new KitMesh.Opening(-tw + (i + .5f) * tw * 2 / nw, Mathf.Min(1.4f, tw * 2 / nw - .5f), y0 + 1f, y0 + 2.6f, (byte)(c.RV.Next(3) == 0 ? 2 : 1)));
            k.Push(new Vector3(0, 0, -td), Quaternion.identity); k.Wall(-tw, tw, y0 + .2f, y0 + th, .3f, ops, wc, c.R); k.Pop();
            k.Push(new Vector3(0, 0, td), Quaternion.Euler(0, 180, 0)); k.Wall(-tw, tw, y0 + .2f, y0 + th, .3f, new List<KitMesh.Opening>(ops), wc, c.R); k.Pop();
            k.Push(new Vector3(tw, 0, 0), Quaternion.Euler(0, -90, 0)); k.Wall(-td, td, y0 + .2f, y0 + th, .3f, null, wc, c.R); k.Pop();
            k.Push(new Vector3(-tw, 0, 0), Quaternion.Euler(0, 90, 0)); k.Wall(-td, td, y0 + .2f, y0 + th, .3f, null, wc, c.R); k.Pop();
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Prism(new Vector3(sx * (tw + .2f), y0 + .2f, sz * (td + .2f)), .2f, .18f, th - .2f, 8, TCol);
            List<Vector3> holes = c.Dmg ? new List<Vector3> { new Vector3(c.F(-tw * .5f, tw * .5f), c.F(-td * .4f, td * .4f), c.F(1f, 1.8f)) } : null;
            float ring = 1.4f, hdR = td + 1.5f; float rise = 1f / Mathf.Max(.02f, G(ring / hdR));
            k.Roof(new Vector3(0, y0 + th - 1.2f, 0), tw + 1.5f, hdR, rise, RoofStyle.Hip, TRoof, Ridge0, Under0, .4f, null, ring);
            k.Roof(new Vector3(0, y0 + th, 0), tw + 1.1f, td + 1.1f, 2.6f, RoofStyle.HipGable, TRoof, Ridge0, Under0, .85f, holes, 0, TFrame);
            if (!string.IsNullOrEmpty(title)) Plaque(c, title, new Vector3(0, y0 + th - .5f, -(td + .25f)), 1.8f, .7f, Quaternion.identity);
        }

        static void CornerTowerKind(Ctx c)
        {
            var s = c.S; var k = c.K;
            if (LiftedKind(c)) return;
            if (s.Hollow)
            {
                var sp = StyleFor(c); sp.Wall = Brick; sp.Plinth = Mul(Brick, .85f); sp.Beam = Mul(Brick, .92f); sp.Frame = Cl(.3f, .3f, .32f); sp.Columns = false; sp.Brackets = false; sp.Plaque = null; sp.Lanterns = false; sp.Lit = 0; sp.NoRoof = true;
                Hall(c, sp); k.Box(new Vector3(0, sp.H + .15f, 0), new Vector3(sp.W + .4f, .3f, sp.D + .4f), Cl(.44f, .43f, .42f));
                GateTower(c, sp.H + .3f, sp.W, sp.D, null); return;
            }
            float baseH = Mathf.Max(3f, s.H - 6f);
            k.BoxT(Vector3.zero, s.W * .5f, s.D * .5f, s.W * .5f - .4f, s.D * .5f - .4f, baseH, Brick);
            for (int i = 1; i <= Mathf.FloorToInt(baseH / 1.8f); i++) k.Box(new Vector3(0, i * 1.8f, 0), new Vector3(s.W - .8f * i * 1.8f / baseH + .06f, .1f, s.D - .8f * i * 1.8f / baseH + .06f), Mul(Brick, .78f));
            GateTower(c, baseH, s.W - .8f, s.D - .8f, null);
        }

        // ================================================================ 宝塔(与 BuildingShell.Pagoda 一致)
        static void PagodaKind(Ctx c)
        {
            var s = c.S; var k = c.K; bool open = s.Boxes.Count > 6 || s.Hollow;
            int tiers = Mathf.Clamp(Mathf.RoundToInt(s.H / 3.4f), 1, 13); float tierH = open ? 3.4f : s.H / tiers, baseW = s.W;
            bool temple = c.Temple; Color wall = temple ? Cl(.8f, .78f, .72f) : Cl(.5f, .44f, .38f), frame = TFrame, col = TCol, roof = temple ? TRoof : c.Pick(RoofsTown);
            var wc = new KitMesh.WallCols { Wall = wall, Plinth = temple ? TPlinth : Mul(wall, .8f), Beam = TBeam, Frame = frame, PlinthH = .45f, BeamH = .3f };
            k.BoxT(new Vector3(0, 0, 0), baseW * .5f + 1.2f, baseW * .5f + 1.2f, baseW * .5f + .9f, baseW * .5f + .9f, .3f, TPlinth);
            int brokenTier = c.Dmg ? Mathf.Max(1, tiers - 1 - c.R.Next(2)) : 99;
            for (int i = 0; i < tiers; i++)
            {
                float w = baseW * (1 - i * .08f), hw = w * .5f, y0 = i * tierH, y1 = y0 + tierH;
                var fr = new List<KitMesh.Opening> { new KitMesh.Opening(0, 1.8f, y0, y0 + Mathf.Min(2.6f, tierH - .5f), (byte)(open ? 0 : 4)) };
                var sd = new List<KitMesh.Opening>(); if (w > 4) sd.Add(new KitMesh.Opening(0, .9f, y0 + 1.2f, y0 + 2.3f, (byte)(c.RV.Next(3) == 0 ? 2 : 1)));
                if (i == brokenTier) sd.Add(new KitMesh.Opening(c.F(-hw * .3f, hw * .3f) + 1.2f, 1.4f, y0 + .6f, y0 + 2.2f, 3));
                k.Push(new Vector3(0, 0, -(hw - .25f)), Quaternion.identity); k.Wall(-(hw - .5f), hw - .5f, y0, y1, .5f, fr, wc, c.R); k.Pop();
                k.Push(new Vector3(0, 0, hw - .25f), Quaternion.Euler(0, 180, 0)); k.Wall(-(hw - .5f), hw - .5f, y0, y1, .5f, new List<KitMesh.Opening>(sd), wc, c.R); k.Pop();
                k.Push(new Vector3(hw - .25f, 0, 0), Quaternion.Euler(0, -90, 0)); k.Wall(-hw, hw, y0, y1, .5f, new List<KitMesh.Opening>(sd), wc, c.R); k.Pop();
                k.Push(new Vector3(-(hw - .25f), 0, 0), Quaternion.Euler(0, 90, 0)); k.Wall(-hw, hw, y0, y1, .5f, new List<KitMesh.Opening>(sd), wc, c.R); k.Pop();
                if (!open) k.Box(new Vector3(0, y0 + 1.3f, -(hw - .26f)), new Vector3(1.75f, 2.5f, .45f), Cl(.12f, .1f, .09f));
                for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Prism(new Vector3(sx * hw, y0, sz * hw), .2f, .18f, tierH, 8, col);
                // 塔檐
                float ring = 1.35f, hR = hw + 1f; float rise = .8f / Mathf.Max(.02f, G(ring / hR));
                List<Vector3> holes = i >= brokenTier ? new List<Vector3> { new Vector3(c.F(-hR, hR), c.F(-hR, hR) > 0 ? hR - .6f : -hR + .6f, 1.2f) } : null;
                k.Roof(new Vector3(0, y1 - .15f, 0), hR, hR, rise, RoofStyle.Pyramid, roof, Ridge0, Under0, .45f, holes, ring);
                Brackets(k, hw - .05f, hw - .05f, y1 - .15f, Cl(.17f, .33f, .33f), Cl(.55f, .16f, .1f));
                if (open)
                {
                    if (i > 0)
                    {
                        float rr = (hw - BuildingShell.Wall - 1.2f) * .5f; if (rr > .05f) for (int sgn = -1; sgn <= 1; sgn += 2) k.Box(new Vector3(0, y0 - .15f, sgn * (hw - BuildingShell.Wall - rr)), new Vector3((hw - BuildingShell.Wall) * 2, .3f, rr * 2), FloorWood);
                    }
                    else k.Box(new Vector3(0, .12f, 0), new Vector3(w - 1f, .04f, w - 1f), FloorStone);
                    for (int q = 0; q < 12; q++)
                    {
                        float a = q * Mathf.PI * 2 / 12f, top = y0 + (q + 1) * tierH / 12f, bot = i == 0 ? y0 : Mathf.Max(y0, top - .35f);
                        k.Box(new Vector3(.8f * Mathf.Cos(a), (bot + top) * .5f, .8f * Mathf.Sin(a)), new Vector3(1.1f, top - bot, .7f), q % 2 == 0 ? Cl(.42f, .4f, .38f) : Cl(.36f, .34f, .33f), Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0));
                    }
                    if (i == 0 && temple) { k.Push(new Vector3(0, .13f, hw - 1.1f), Quaternion.identity); SeatedBuddha(c, Mathf.Min(1.8f, tierH * .5f), 2, false); k.Pop(); }
                    for (int sx = -1; sx <= 1; sx += 2) Candle(c, new Vector3(sx * (hw - .8f), y0 + .1f, -(hw - .9f)), .25f);
                }
            }
            // 塔顶 + 塔刹
            float topY = tiers * tierH, tw = baseW * (1 - (tiers - 1) * .08f) * .5f + .8f;
            k.Push(new Vector3(0, topY, 0), c.Dmg ? Quaternion.Euler(c.F(-14, 14), 0, c.F(-14, 14)) : Quaternion.identity);
            k.Roof(new Vector3(0, -.15f, 0), tw, tw, 2.2f, RoofStyle.Pyramid, roof, Ridge0, Under0, .45f);
            k.Prism(new Vector3(0, 1.9f, 0), .55f, .45f, .5f, 8, Mul(Gold, .8f));
            k.Prism(new Vector3(0, 2.3f, 0), .09f, .07f, 3.2f, 6, GoldDark);
            for (int i = 0; i < 6; i++) k.Prism(new Vector3(0, 2.55f + i * .38f, 0), .5f - i * .05f, .48f - i * .05f, .12f, 10, Gold);
            k.Ellipsoid(new Vector3(0, 5.6f, 0), new Vector3(.28f, .34f, .28f), Gold, 8, 5);
            k.Pop();
            Lantern(c, new Vector3(-1.6f, 2.6f, -(baseW * .5f + .55f)), .9f, true); Lantern(c, new Vector3(1.6f, 2.6f, -(baseW * .5f + .55f)), .9f, !c.Dmg);
        }

        // ================================================================ 亭 / 牌坊 / 桥 / 井 / 摊
        static void PavilionKind(Ctx c)
        {
            var s = c.S; var k = c.K; float hw = s.W * .5f, hd = s.D * .5f, H = Mathf.Max(2.8f, s.H * .62f), rise = Mathf.Max(1.2f, s.H - H);
            bool boxes = s.Boxes.Count > 1; if (boxes) { H = s.H; rise = Mathf.Max(1.6f, s.RoofH * 2.2f); float m = 0; foreach (var b in s.Boxes) if (b.Y0 < .5f) { Vector3 p; Quaternion r; Vector3 sz; BoxLocal(s, b, out p, out r, out sz); m = Mathf.Max(m, Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z))); } if (m > .5f) { hw = m + .35f; hd = m + .35f; } }
            bool post = (s.Name ?? "").Contains("驿"); Color col = post ? ColBrown : ColRed, roof = c.Temple ? TRoof : c.Pick(RoofsTown);
            k.BoxT(Vector3.zero, hw + .3f, hd + .3f, hw, hd, .3f, TPlinth);
            int nx = boxes ? 1 : Mathf.Max(1, Mathf.RoundToInt(s.W / 3.5f)), nz = boxes ? 1 : Mathf.Max(1, Mathf.RoundToInt(s.D / 3.5f)); int missing = c.Dmg ? c.R.Next(4) : -1, idx = 0;
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
                {
                    if (i != 0 && i != nx && j != 0 && j != nz) continue; float x = Mathf.Lerp(-hw + .35f, hw - .35f, i / (float)nx), z = Mathf.Lerp(-hd + .35f, hd - .35f, j / (float)nz);
                    if (idx++ == missing) { k.Beam(new Vector3(x, .3f, z), new Vector3(x + 1.8f, .4f, z + 1.2f), .3f, .3f, col); continue; }
                    k.Prism(new Vector3(x, .3f, z), .2f, .18f, H - .3f, 8, col);
                }
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(new Vector3(0, .75f, sd * (hd - .35f)), new Vector3(s.W - .7f, .08f, .4f), Wood); k.Box(new Vector3(sd * (hw - .35f), .75f, .4f), new Vector3(.4f, .08f, s.D - 1.5f), Wood); }
            k.Box(new Vector3(0, H - .2f, -(hd - .35f)), new Vector3(s.W - .5f, .3f, .25f), TBeam); k.Box(new Vector3(0, H - .2f, hd - .35f), new Vector3(s.W - .5f, .3f, .25f), TBeam);
            List<Vector3> holes = c.Dmg || post ? new List<Vector3> { new Vector3(c.F(-hw * .5f, hw * .5f), c.F(-hd * .5f, hd * .5f), c.F(.8f, 1.5f)) } : null;
            k.Roof(new Vector3(0, H, 0), hw + .8f, hd + .8f, rise, Mathf.Abs(s.W - s.D) < .8f ? RoofStyle.Pyramid : RoofStyle.HipGable, roof, Ridge0, Under0, .65f, holes, 0, col);
            if (post) Plaque(c, "驿亭", new Vector3(0, H - .65f, -(hd - .2f)), 1.3f, .55f, Quaternion.identity);
            if (!c.Dmg) Lantern(c, new Vector3(0, H - .7f, 0), .9f, c.R.Next(2) == 0);
        }

        static void ArchwayKind(Ctx c)
        {
            var s = c.S; var k = c.K; float W = s.W, H = s.H; Color st = Cl(.56f, .55f, .52f), stD = Mul(st, .85f), roof = c.Pick(RoofsTown);
            bool four = W >= 7; float[] xs = four ? new[] { -W * .44f, -W * .16f, W * .16f, W * .44f } : new[] { -W * .4f, W * .4f };
            var posts = new List<float>(); foreach (var b in s.Boxes) if (b.Y0 < .5f && s.Boxes.Count > 1) { Vector3 p; Quaternion r; Vector3 sz; BoxLocal(s, b, out p, out r, out sz); posts.Add(p.x); }
            if (posts.Count >= 2) { posts.Sort(); xs = posts.ToArray(); four = false; W = Mathf.Max(W, (xs[xs.Length - 1] - xs[0]) / .8f); }
            int broken = c.Dmg ? c.R.Next(xs.Length) : -1;
            for (int i = 0; i < xs.Length; i++)
            {
                float ph = i == broken ? H * .4f : (posts.Count >= 2 ? Mathf.Min(H, 8.2f) : H * .8f); k.Box(new Vector3(xs[i], ph * .5f, 0), new Vector3(.55f, ph, .55f), st);
                k.Box(new Vector3(xs[i], .45f, 0), new Vector3(.75f, .9f, 1.5f), stD);
                for (int sd = -1; sd <= 1; sd += 2) { k.Push(new Vector3(xs[i], 1.05f, sd * .55f), Quaternion.Euler(0, 0, 90)); k.Prism(new Vector3(0, -.15f, 0), .32f, .32f, .3f, 10, st); k.Pop(); }
            }
            float beamY = H * .58f, panY = H * .74f, panH = H * .16f, upY = H * .84f, roofY = H * .86f;
            if (posts.Count >= 2) { beamY = Mathf.Min(H - 1.6f, 6.25f); panY = beamY + .8f; panH = .9f; upY = beamY + 1.5f; roofY = beamY + 1.7f; }   // 额枋在门洞(高 6)之上
            k.Box(new Vector3(0, beamY, 0), new Vector3(W - .2f, .5f, .45f), st);
            k.Box(new Vector3(0, panY, 0), new Vector3(W * (four ? .36f : .7f), panH, .3f), stD);
            Plaque(c, Title(c, ArchNames) ?? "节孝流芳", new Vector3(0, panY, -.2f), W * (four ? .3f : .58f), panH * .75f, Quaternion.identity);
            k.Box(new Vector3(0, upY, 0), new Vector3(W * (four ? .4f : .76f), .35f, .4f), st);
            List<Vector3> holes = c.Dmg ? new List<Vector3> { new Vector3(c.F(-1, 1), 0, 1.1f) } : null;
            k.Roof(new Vector3(0, roofY, 0), W * (four ? .22f : .4f) + .5f, .75f, Mathf.Max(1.1f, H * .14f), RoofStyle.HipGable, roof, Ridge0, Under0, .45f, holes, 0, stD);
            if (four) for (int sd = -1; sd <= 1; sd += 2) { if (c.Dmg && sd == (broken < 2 ? -1 : 1)) continue; k.Box(new Vector3(sd * W * .3f, H * .64f, 0), new Vector3(W * .26f, .3f, .35f), st); k.Roof(new Vector3(sd * W * .3f, H * .66f, 0), W * .15f + .35f, .6f, H * .1f, RoofStyle.HipGable, roof, Ridge0, Under0, .4f, null, 0, stD); }
            if (c.Dmg) Scatter(c, W * .5f + 1f, 2f, 10, st, .3f, 0, 0);
        }

        static void BridgeKind(Ctx c)
        {
            var s = c.S; var k = c.K;
            if ((s.Name ?? "").Contains("码头"))
            {   // 木码头: 平台 + 桩 + 系船柱
                float hw0 = s.W * .5f, hd0 = s.D * .5f, top = Mathf.Max(.2f, s.H);
                int np = Mathf.Max(2, Mathf.RoundToInt(s.D / .45f)); for (int i = 0; i < np; i++) k.Box(new Vector3(0, top - .06f, -hd0 + (i + .5f) * s.D / np), new Vector3(s.W, .12f, s.D / np - .05f), Mul(Plank, c.FV(.85f, 1.1f)));
                for (int sx = -1; sx <= 1; sx += 2) for (int i = 0; i < 4; i++) k.Prism(new Vector3(sx * (hw0 - .15f), -1f, Mathf.Lerp(-hd0 + .3f, hd0 - .3f, i / 3f)), .14f, .14f, top + 1.3f, 6, WoodD);
                k.Box(new Vector3(0, top * .5f - .5f, 0), new Vector3(s.W - .3f, top + 1f, s.D - .3f), Mul(Plank, .6f));
                for (int i = 0; i < 2; i++) k.Prism(new Vector3(-hw0 + .4f, top, i == 0 ? -hd0 + 1 : hd0 - 1), .12f, .1f, .5f, 6, Cl(.3f, .3f, .3f));
                for (int i = 0; i < 3; i++) Crate(k, new Vector3(c.F(-hw0 + .6f, hw0 - .6f), top, c.F(-hd0 + 1, hd0 - 1)), c.F(.5f, .8f), Plank);
                return;
            }
            if (s.Boxes.Count > 2)
            {   // TownPlan 的石桥: 桥面是几级台阶(拱形)
                Color st0 = Cl(.5f, .49f, .46f), stL0 = Cl(.6f, .59f, .56f); float minX = 0, maxX = 0;
                foreach (var b in s.Boxes)
                {
                    Vector3 p; Quaternion r; Vector3 sz; BoxLocal(s, b, out p, out r, out sz);
                    k.Box(new Vector3(p.x, b.Y1 * .5f - .3f, p.z), new Vector3(sz.x + .02f, b.Y1 + .6f, sz.z), st0, r); k.Box(new Vector3(p.x, b.Y1 - .05f, p.z), new Vector3(sz.x + .04f, .1f, sz.z + .04f), stL0, r);
                    for (int sd = -1; sd <= 1; sd += 2) { k.Box(new Vector3(p.x, b.Y1 + .4f, p.z + sd * (sz.z * .5f - .15f)), new Vector3(sz.x + .02f, .7f, .25f), stL0, r); k.Box(new Vector3(p.x - sz.x * .5f, b.Y1 + .5f, p.z + sd * (sz.z * .5f - .15f)), new Vector3(.32f, 1f, .32f), st0, r); }
                    minX = Mathf.Min(minX, p.x - sz.x * .5f); maxX = Mathf.Max(maxX, p.x + sz.x * .5f);
                }
                for (int sd = -1; sd <= 1; sd += 2) k.Ellipsoid(new Vector3(sd < 0 ? minX : maxX, .9f, 0), new Vector3(.3f, .3f, .3f), st0, 6, 3);
                return;
            }
            bool alongX = s.W >= s.D; float span = alongX ? s.W : s.D, wid = alongX ? s.D : s.W, H = Mathf.Max(.8f, s.H);
            k.Push(Vector3.zero, alongX ? Quaternion.identity : Quaternion.Euler(0, 90, 0));
            Color st = Cl(.5f, .49f, .46f), stD = Mul(st, .82f), stL = Cl(.58f, .57f, .54f);
            float a = span * .5f - 1.6f, deckW = wid - .5f; int n = 14;
            k.Box(new Vector3(0, H - .17f, 0), new Vector3(span, .34f, deckW), stL);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                k.BoxT(new Vector3(sd * (span * .5f - .8f), -1.6f, 0), .8f, deckW * .5f, .8f, deckW * .5f, H - .34f + 1.6f, stD);
                // 拱腹: 按半椭圆分段填拱肩
                for (int i = 0; i < n; i++)
                {
                    float x0 = -a + i * 2 * a / n, x1 = x0 + 2 * a / n, xm = (x0 + x1) * .5f; float ya = (H - .5f) * Mathf.Sqrt(Mathf.Max(0, 1 - (xm / a) * (xm / a))) - .3f;
                    if (sd < 0) { k.Box(new Vector3(xm, (ya + H - .34f) * .5f, 0), new Vector3(x1 - x0 + .02f, Mathf.Max(.05f, H - .34f - ya), deckW), st); k.Box(new Vector3(xm, ya - .06f, 0), new Vector3(x1 - x0 + .02f, .14f, deckW + .1f), stD); }
                }
                k.Box(new Vector3(0, H + .32f, sd * (deckW * .5f - .12f)), new Vector3(span, .5f, .22f), stL);
                int np = Mathf.Max(2, Mathf.RoundToInt(span / 1.6f)); for (int i = 0; i <= np; i++) { float x = Mathf.Lerp(-span * .5f + .2f, span * .5f - .2f, i / (float)np); k.Box(new Vector3(x, H + .45f, sd * (deckW * .5f - .12f)), new Vector3(.3f, .9f, .3f), st); k.Ellipsoid(new Vector3(x, H + 1f, sd * (deckW * .5f - .12f)), new Vector3(.16f, .14f, .16f), st, 6, 3); }
                for (int q = 0; q < 3; q++) k.Box(new Vector3(sd * (span * .5f + .3f + q * .55f), (H - .2f) * (1 - (q + 1) / 4f) * .5f, 0), new Vector3(.55f, Mathf.Max(.1f, (H - .2f) * (1 - (q + 1) / 4f)), deckW), stL);
            }
            k.Pop();
        }

        static void WellKind(Ctx c)
        {
            var k = c.K; float r = Mathf.Clamp(Mathf.Min(c.S.W, c.S.D) * .46f, .6f, 1.2f); Color st = Cl(.5f, .49f, .47f);
            k.Prism(Vector3.zero, r + .25f, r + .2f, .12f, 10, Mul(st, .8f), .3f);
            k.Prism(new Vector3(0, .1f, 0), r, r * .96f, .72f, 8, st, .2f);
            k.Prism(new Vector3(0, .8f, 0), r * .98f, r * .98f, .08f, 8, Cl(.58f, .57f, .54f), .2f, 1, 1, false);
            k.Prism(new Vector3(0, .5f, 0), r * .72f, r * .72f, .32f, 8, Cl(.06f, .1f, .13f), .2f);
            float top = Mathf.Max(1.6f, c.S.H + .4f);
            k.Push(Vector3.zero, c.Dmg ? Quaternion.Euler(0, 0, c.F(14, 24)) : Quaternion.identity);
            for (int sd = -1; sd <= 1; sd += 2) k.Box(new Vector3(sd * (r + .05f), top * .5f + .2f, 0), new Vector3(.16f, top, .16f), WoodD);
            k.Push(new Vector3(0, top - .1f, 0), Quaternion.Euler(0, 0, 90)); k.Prism(new Vector3(0, -r - .1f, 0), .14f, .14f, r * 2 + .2f, 8, Wood); k.Pop();
            k.Box(new Vector3(r + .3f, top - .1f, -.2f), new Vector3(.08f, .08f, .4f), WoodD);
            k.Beam(new Vector3(0, top - .15f, 0), new Vector3(0, .95f, 0), .03f, .03f, Cl(.55f, .48f, .35f));
            k.Pop();
            k.Prism(new Vector3(c.Dmg ? r + .5f : 0, c.Dmg ? 0 : .85f, c.Dmg ? -.6f : 0), .2f, .17f, .28f, 8, Wood);
        }

        static void StallKind(Ctx c)
        {
            var s = c.S; var k = c.K; float w = Mathf.Max(1.6f, s.W), d = Mathf.Max(1f, s.D); Color[] cloths = { Cl(.2f, .27f, .5f), Cl(.55f, .16f, .12f), Cl(.62f, .5f, .28f), Cl(.3f, .42f, .32f) };
            bool fallen = (s.Name ?? "").Contains("翻倒"), cart = (s.Name ?? "").Contains("板车");
            if (cart)
            {   // 板车: 车板 + 两轮 + 车把
                k.Box(new Vector3(0, .75f, 0), new Vector3(w * .9f, .1f, d * .8f), Wood); for (int sd = -1; sd <= 1; sd += 2) { k.Push(new Vector3(0, .55f, sd * d * .45f), Quaternion.Euler(90, 0, 0)); k.Prism(new Vector3(0, -.06f, 0), .55f, .55f, .12f, 10, WoodD); k.Pop(); k.Box(new Vector3(0, .9f, sd * d * .38f), new Vector3(w * .9f, .2f, .06f), Wood); }
                for (int sd = -1; sd <= 1; sd += 2) k.Beam(new Vector3(-w * .45f, .78f, sd * d * .3f), new Vector3(-w * .45f - 1.4f, .2f, sd * d * .3f), .08f, .08f, WoodD);
                for (int i = 0; i < 3; i++) Sack(k, new Vector3(c.F(-w * .3f, w * .3f), .8f, c.F(-d * .2f, d * .2f)));
                return;
            }
            if (fallen) c.Dmg = true;
            Color cloth = c.Pick(cloths); var goods = new[] { Cl(.75f, .55f, .25f), Cl(.6f, .2f, .15f), Cl(.4f, .55f, .3f), Cl(.82f, .78f, .65f), Cl(.35f, .25f, .18f) };
            k.Push(Vector3.zero, c.Dmg ? Quaternion.Euler(c.F(-8, 8), c.F(-20, 20), c.F(18, 30)) : Quaternion.identity);
            if (c.Dmg) k.Push(new Vector3(0, -.25f, 0), Quaternion.identity); else k.Push(Vector3.zero, Quaternion.identity);
            Table(k, Vector3.zero, w * .9f, d * .75f, .85f, Wood);
            if (!c.Dmg) for (int i = 0; i < 5; i++) { float x = Mathf.Lerp(-w * .35f, w * .35f, i / 4f); if (i % 2 == 0) k.Prism(new Vector3(x, .85f, c.F(-.15f, .15f)), .22f, .28f, .18f, 8, Cl(.55f, .42f, .25f)); else k.Box(new Vector3(x, .95f, c.F(-.15f, .15f)), new Vector3(.3f, .2f, .25f), goods[c.R.Next(goods.Length)]); }
            k.Pop();
            for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Box(new Vector3(sx * w * .48f, sz < 0 ? 1.15f : 1.05f, sz * d * .45f), new Vector3(.08f, sz < 0 ? 2.3f : 2.1f, .08f), WoodD);
            k.Box(new Vector3(0, 2.25f, 0), new Vector3(w + .3f, .05f, d + .5f), cloth, Quaternion.Euler(c.Dmg ? 0 : 8, 0, 0));
            if (!c.Dmg) for (int i = 0; i < 6; i++) k.Box(new Vector3(Mathf.Lerp(-w * .5f, w * .5f, i / 5f), 2.05f, -(d * .5f + .25f)), new Vector3(w / 6f - .05f, .3f, .03f), Mul(cloth, i % 2 == 0 ? 1 : .8f));
            k.Pop();
            if (c.Dmg) for (int i = 0; i < 6; i++) { float x = c.F(-w, w), z = c.F(-d, d); if (i % 2 == 0) k.Ellipsoid(new Vector3(x, .1f, z), new Vector3(.18f, .12f, .18f), goods[c.R.Next(goods.Length)], 6, 3); else k.Box(new Vector3(x, .08f, z), new Vector3(.3f, .16f, .25f), goods[c.R.Next(goods.Length)], Quaternion.Euler(0, c.F(0, 90), 0)); }
        }

        // ================================================================ 树
        static void TreeKind(Ctx c)
        {
            var s = c.S; string n = s.Name ?? ""; float H = Mathf.Max(3f, s.H);
            if (n.Contains("柏")) Cypress(c.K, Vector3.zero, H, c.RV, c.Dmg);
            else if (n.Contains("松")) Pine(c.K, Vector3.zero, H, c.RV);
            else if (n.Contains("柳")) Willow(c.K, Vector3.zero, H, c.RV, c.Dmg);
            else BroadTree(c.K, Vector3.zero, H, c.RV, !c.Temple && c.RV.NextDouble() < .4, c.Dmg);
        }
        public static void Pine(KitMesh k, Vector3 p, float h, System.Random r)
        {
            k.Prism(p, h * .04f, h * .025f, h * .55f, 6, Cl(.24f, .15f, .11f));
            int layers = 4 + r.Next(2); float rot = (float)r.NextDouble() * 6;
            for (int i = 0; i < layers; i++)
            {
                float t = i / (float)(layers - 1); Color g = Cl(.09f, .27f + (float)r.NextDouble() * .06f, .2f) * (.85f + .25f * t); g.a = 1;
                k.Prism(p + new Vector3(((float)r.NextDouble() - .5f) * h * .03f, h * (.26f + t * .52f), 0), h * (.3f - t * .19f), 0, h * .3f, 7, g, rot + i);
            }
        }
        public static void Cypress(KitMesh k, Vector3 p, float h, System.Random r, bool broken)
        {
            k.Prism(p, h * .05f, h * .035f, h * .6f, 6, Cl(.26f, .18f, .13f));
            k.Beam(p + new Vector3(0, h * .3f, 0), p + new Vector3(h * .12f, h * .52f, h * .05f), h * .03f, h * .03f, Cl(.26f, .18f, .13f));
            int blobs = broken ? 3 : 5;
            for (int i = 0; i < blobs; i++)
            {
                float t = i / 4f; Color g = Cl(.07f, .2f + (float)r.NextDouble() * .05f, .15f) * (.9f + .2f * t); g.a = 1;
                float rr = h * (.17f - t * .07f); k.Ellipsoid(p + new Vector3(((float)r.NextDouble() - .5f) * h * .06f, h * (.38f + t * .5f), ((float)r.NextDouble() - .5f) * h * .06f), new Vector3(rr, h * .14f, rr), g, 8, 4);
            }
            if (broken) { k.Beam(p + new Vector3(0, h * .62f, 0), p + new Vector3(h * .08f, h * .74f, 0), h * .04f, h * .04f, Cl(.55f, .45f, .32f)); }
        }
        public static void Willow(KitMesh k, Vector3 p, float h, System.Random r, bool broken)
        {
            Color bark = Cl(.25f, .2f, .15f); k.Prism(p, h * .07f, h * .05f, h * .45f, 7, bark);
            int nb = broken ? 2 : 4;
            for (int i = 0; i < nb; i++)
            {
                float a = i * Mathf.PI * 2 / nb + (float)r.NextDouble(); Vector3 b0 = p + new Vector3(0, h * .42f, 0), b1 = b0 + new Vector3(Mathf.Cos(a) * h * .2f, h * .3f, Mathf.Sin(a) * h * .2f);
                k.Beam(b0, b1, h * .03f, h * .03f, bark);
                for (int q = 0; q < 6; q++)
                {
                    float aa = a + (q - 2.5f) * .35f, rr = h * (.14f + (float)r.NextDouble() * .12f); Vector3 top = b1 + new Vector3(Mathf.Cos(aa) * rr, -h * .02f, Mathf.Sin(aa) * rr);
                    Color g = Cl(.22f + (float)r.NextDouble() * .06f, .34f + (float)r.NextDouble() * .06f, .18f);
                    k.Box(top - new Vector3(0, h * .22f, 0), new Vector3(h * .05f, h * .45f, h * .05f), g, Quaternion.Euler(0, aa * Mathf.Rad2Deg, 4));
                }
                k.Ellipsoid(b1, new Vector3(h * .18f, h * .08f, h * .18f), Cl(.2f, .32f, .17f), 6, 3);
            }
        }
        public static void BroadTree(KitMesh k, Vector3 p, float h, System.Random r, bool bare, bool broken)
        {
            Color bark = Cl(.26f, .19f, .14f); k.Prism(p, h * .07f, h * .045f, h * .5f, 7, bark);
            int nb = bare ? 5 : 3; var tips = new List<Vector3>();
            for (int i = 0; i < nb; i++)
            {
                float a = i * Mathf.PI * 2 / nb + (float)r.NextDouble(); Vector3 b0 = p + new Vector3(0, h * (.4f + (float)r.NextDouble() * .1f), 0);
                Vector3 b1 = b0 + new Vector3(Mathf.Cos(a) * h * .22f, h * (.2f + (float)r.NextDouble() * .12f), Mathf.Sin(a) * h * .22f);
                if (broken && i == 0) { k.Beam(p + new Vector3(h * .3f, .15f, 0), p + new Vector3(h * .6f, .3f, h * .15f), h * .04f, h * .04f, bark); continue; }
                k.Beam(b0, b1, h * .035f, h * .035f, bark); tips.Add(b1);
                if (bare) { Vector3 b2 = b1 + new Vector3(Mathf.Cos(a + .6f) * h * .12f, h * .12f, Mathf.Sin(a + .6f) * h * .12f); k.Beam(b1, b2, h * .018f, h * .018f, bark); k.Beam(b1, b1 + new Vector3(Mathf.Cos(a - .7f) * h * .1f, h * .14f, Mathf.Sin(a - .7f) * h * .1f), h * .015f, h * .015f, bark); }
            }
            if (bare) return;
            k.Ellipsoid(p + new Vector3(0, h * .78f, 0), new Vector3(h * .3f, h * .2f, h * .3f), Cl(.14f, .3f, .17f), 8, 5);
            foreach (var t in tips) { Color g = Cl(.12f + (float)r.NextDouble() * .05f, .27f + (float)r.NextDouble() * .06f, .15f); k.Ellipsoid(t + new Vector3(0, h * .05f, 0), new Vector3(h * .2f, h * .15f, h * .2f), g, 8, 4); }
        }

        // ================================================================ 佛像 / 心灯 / 香炉 / 灵塔 / 土地
        static void StatueKind(Ctx c)
        {
            var s = c.S; string n = s.Name ?? ""; float H = Mathf.Max(1.2f, s.H);
            if (n.Contains("弥勒")) Maitreya(c, H, c.Dmg);
            else if (n.Contains("天王"))
            {
                int idx = n.Contains("持国") ? 0 : n.Contains("增长") ? 1 : n.Contains("广目") ? 2 : n.Contains("多闻") ? 3 : 6; KingFigure(c, H, idx, c.Dmg);
            }
            else if (n.Contains("佛")) SeatedBuddha(c, H, n.Contains("药师") ? 0 : n.Contains("阿弥陀") ? 2 : 1, c.Dmg);
            else if (n.Contains("土地")) EarthGod(c, H);
            else KingFigure(c, H, 6, c.Dmg);
        }

        static readonly Color Robe = Cl(.78f, .56f, .2f), HairB = Cl(.1f, .14f, .28f), RedEdge = Cl(.58f, .16f, .1f), StoneD = Cl(.36f, .32f, .3f);
        /// <summary>结跏趺坐佛 + 莲座 + 背光/头光。mudra: 0 药师(托钵) 1 释迦(触地印) 2 阿弥陀(定印)。</summary>
        static void SeatedBuddha(Ctx c, float H, int mudra, bool dmg)
        {
            var k = c.K; float s = H / 7.2f;
            k.Prism(V(0, 0, 0), 1.95f * s, 1.85f * s, .45f * s, 8, StoneD, Mathf.PI / 8);
            k.Prism(V(0, .45f * s, 0), 1.6f * s, 1.6f * s, .35f * s, 8, GoldDark, Mathf.PI / 8);
            k.Prism(V(0, .8f * s, 0), 1.35f * s, 1.8f * s, .55f * s, 12, Gold);
            for (int i = 0; i < 14; i++)
            {
                if (dmg && i % 4 == 1) continue; float a = i * Mathf.PI * 2 / 14; var dir = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                k.Box(dir * 1.62f * s + V(0, 1.12f * s, 0), V(.55f * s, .6f * s, .12f * s), i % 2 == 0 ? Gold : Cl(.86f, .52f, .42f), Quaternion.LookRotation(dir) * Quaternion.Euler(25, 0, 0));
            }
            float y0 = 1.35f * s;
            // 背光(先画, 在身后)
            k.Disc(V(0, y0 + 2.6f * s, .9f * s), 1.95f * s, 2.55f * s, .14f * s, GoldDark, 18);
            k.Disc(V(0, y0 + 2.6f * s, .82f * s), 1.62f * s, 2.2f * s, .04f * s, Cl(.72f, .5f, .18f), 18);
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI * 2 / 16; k.Box(V(Mathf.Cos(a) * 1.95f * s, y0 + 2.6f * s + Mathf.Sin(a) * 2.55f * s, .9f * s), V(.22f * s, .45f * s, .1f * s), Gold, Quaternion.Euler(0, 0, a * Mathf.Rad2Deg - 90)); }
            k.Ellipsoid(V(0, y0 + .35f * s, -.2f * s), V(1.42f * s, .42f * s, .88f * s), Robe, 10, 5);
            for (int sd = -1; sd <= 1; sd += 2) k.Ellipsoid(V(sd * .5f * s, y0 + .68f * s, -.52f * s), V(.3f * s, .1f * s, .2f * s), Gold, 6, 3);
            k.Ellipsoid(V(0, y0 + 1.6f * s, .05f * s), V(.86f * s, 1.15f * s, .58f * s), Robe, 10, 6);
            k.Beam(V(-.62f * s, y0 + 2.45f * s, -.38f * s), V(.58f * s, y0 + 1.0f * s, -.52f * s), .2f * s, .08f * s, RedEdge);
            k.Ellipsoid(V(0, y0 + 2.25f * s, -.3f * s), V(.38f * s, .4f * s, .2f * s), Gold, 6, 4);
            if (dmg) k.Beam(V(-.5f * s, y0 + 2.2f * s, -.55f * s), V(.3f * s, y0 + .9f * s, -.6f * s), .06f * s, .04f * s, Cl(.15f, .1f, .05f));
            Vector3 elL = V(-1.0f * s, y0 + 1.35f * s, -.2f * s), elR = V(1.0f * s, y0 + 1.35f * s, -.2f * s);
            for (int sd = -1; sd <= 1; sd += 2) { k.Ellipsoid(V(sd * .76f * s, y0 + 2.3f * s, .05f * s), V(.34f * s, .34f * s, .34f * s), Robe, 6, 4); k.Limb(Robe, .34f * s, V(sd * .82f * s, y0 + 2.25f * s, .02f * s), sd < 0 ? elL : elR); }
            Vector3 lapL = V(-.16f * s, y0 + .82f * s, -.62f * s), lapR = V(.16f * s, y0 + .82f * s, -.62f * s);
            k.Limb(Robe, .28f * s, elL, lapL); k.Ellipsoid(lapL, V(.17f * s, .1f * s, .14f * s), Gold, 6, 3);
            if (!dmg)
            {
                if (mudra == 1) { Vector3 kn = V(1.02f * s, y0 + .55f * s, -.88f * s); k.Limb(Robe, .28f * s, elR, kn); k.Limb(Gold, .15f * s, kn, V(1.06f * s, y0 + .12f * s, -.98f * s)); }
                else if (mudra == 0) { Vector3 hd = V(.86f * s, y0 + .76f * s, -.82f * s); k.Limb(Robe, .28f * s, elR, hd); k.Ellipsoid(hd, V(.16f * s, .1f * s, .14f * s), Gold, 6, 3); }
                else { k.Limb(Robe, .28f * s, elR, lapR); k.Ellipsoid(lapR, V(.17f * s, .1f * s, .14f * s), Gold, 6, 3); }
            }
            if (mudra == 0) k.Prism(V(-.08f * s, y0 + .86f * s, -.64f * s), .2f * s, .26f * s, .2f * s, 10, Cl(.2f, .35f, .7f));
            k.Prism(V(0, y0 + 2.55f * s, 0), .22f * s, .22f * s, .32f * s, 8, Gold);
            Vector3 hc = dmg ? V(1.9f * s, .5f * s, -1.9f * s) : V(0, y0 + 3.2f * s, -.02f * s);
            k.Push(hc, dmg ? Quaternion.Euler(0, 30, 75) : Quaternion.identity);
            k.Ellipsoid(V(0, 0, 0), V(.5f * s, .6f * s, .52f * s), Gold, 10, 6);
            k.Ellipsoid(V(0, .25f * s, .1f * s), V(.53f * s, .42f * s, .5f * s), HairB, 10, 5);
            k.Ellipsoid(V(0, .68f * s, .08f * s), V(.26f * s, .24f * s, .26f * s), HairB, 8, 4);
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(V(sd * .5f * s, -.12f * s, .05f * s), V(.1f * s, .62f * s, .2f * s), Gold); k.Box(V(sd * .19f * s, .03f * s, -.49f * s), V(.2f * s, .035f * s, .03f * s), Cl(.25f, .15f, .08f)); }
            k.Box(V(0, -.3f * s, -.48f * s), V(.16f * s, .03f * s, .03f * s), Cl(.55f, .2f, .12f));
            int sb = k.Sub; k.Sub = 1; k.Box(V(0, .17f * s, -.51f * s), V(.06f * s, .06f * s, .02f * s), Cl(1f, .9f, .6f));
            if (!dmg) k.Disc(V(0, .05f * s, .62f * s), .95f * s, .95f * s, .05f * s, Cl(.95f, .74f, .34f), 16);
            k.Sub = sb;
            if (!dmg) Glow(c.T, k.ToLocal(V(0, .05f * s, .45f * s)), 3.2f * s, new Color(1f, .72f, .3f, .35f));
            k.Pop();
        }

        static void Maitreya(Ctx c, float H, bool dmg)
        {
            var k = c.K; float s = H / 3.4f;
            k.Prism(V(0, 0, 0), 1.2f * s, 1.15f * s, .5f * s, 8, StoneD, Mathf.PI / 8);
            k.Prism(V(0, .5f * s, 0), .95f * s, 1.15f * s, .3f * s, 12, Gold);
            float y0 = .8f * s;
            k.Ellipsoid(V(-.4f * s, y0 + .2f * s, -.45f * s), V(.58f * s, .26f * s, .5f * s), Robe, 8, 4);
            k.Limb(Robe, .4f * s, V(.35f * s, y0 + .2f * s, -.1f * s), V(.55f * s, y0 + .75f * s, -.72f * s), V(.58f * s, y0 + .08f * s, -.92f * s));
            k.Ellipsoid(V(0, y0 + .75f * s, -.15f * s), V(.82f * s, .78f * s, .72f * s), Gold, 10, 6);
            k.Ellipsoid(V(0, y0 + 1.3f * s, .02f * s), V(.76f * s, .5f * s, .56f * s), Robe, 10, 5);
            k.Beam(V(-.5f * s, y0 + 1.55f * s, -.45f * s), V(-.4f * s, y0 + .4f * s, -.75f * s), .12f * s, .06f * s, RedEdge); k.Beam(V(.5f * s, y0 + 1.55f * s, -.45f * s), V(.4f * s, y0 + .4f * s, -.75f * s), .12f * s, .06f * s, RedEdge);
            k.Limb(Robe, .26f * s, V(.7f * s, y0 + 1.4f * s, 0), V(.8f * s, y0 + .9f * s, -.4f * s), V(.6f * s, y0 + .86f * s, -.78f * s));
            k.Ellipsoid(V(.6f * s, y0 + .86f * s, -.8f * s), V(.13f * s, .1f * s, .13f * s), Gold, 6, 3);
            if (!dmg) k.Limb(Robe, .26f * s, V(-.7f * s, y0 + 1.4f * s, 0), V(-.92f * s, y0 + .78f * s, -.22f * s), V(-1.0f * s, y0 + .55f * s, -.35f * s));
            k.Ellipsoid(V(-1.05f * s, y0 + .35f * s, -.3f * s), V(.42f * s, .46f * s, .42f * s), Cl(.76f, .63f, .4f), 8, 5);
            Vector3 hc = dmg ? V(1.1f * s, .3f * s, -1.1f * s) : V(0, y0 + 1.98f * s, -.05f * s);
            k.Push(hc, dmg ? Quaternion.Euler(0, 0, 70) : Quaternion.identity);
            k.Ellipsoid(V(0, 0, 0), V(.46f * s, .46f * s, .43f * s), Gold, 10, 6);
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(V(sd * .46f * s, -.12f * s, .02f * s), V(.1f * s, .5f * s, .2f * s), Gold); k.Box(V(sd * .17f * s, .06f * s, -.41f * s), V(.16f * s, .03f * s, .03f * s), Cl(.25f, .15f, .08f), Quaternion.Euler(0, 0, sd * 15)); }
            k.Box(V(0, -.18f * s, -.42f * s), V(.3f * s, .05f * s, .03f * s), Cl(.55f, .2f, .12f)); k.Box(V(-.15f * s, -.15f * s, -.41f * s), V(.06f * s, .06f * s, .03f * s), Cl(.55f, .2f, .12f)); k.Box(V(.15f * s, -.15f * s, -.41f * s), V(.06f * s, .06f * s, .03f * s), Cl(.55f, .2f, .12f));
            k.Pop();
        }

        static readonly Color[] KingAccent = { Cl(.82f, .8f, .74f), Cl(.22f, .35f, .62f), Cl(.68f, .18f, .14f), Cl(.22f, .48f, .3f), Cl(.62f, .22f, .15f), Cl(.25f, .35f, .55f), Cl(.45f, .45f, .45f) };
        /// <summary>站像: 0 持国(琵琶) 1 增长(宝剑) 2 广目(龙蛇+宝珠) 3 多闻(宝幢+银鼠) 4/5 哼哈二将 6 无持物。</summary>
        static void KingFigure(Ctx c, float H, int idx, bool dmg)
        {
            var k = c.K; float s = H / 4.6f; Color acc = KingAccent[Mathf.Clamp(idx, 0, 6)], armor = Cl(.55f, .42f, .2f), skin = Color.Lerp(acc, Cl(.85f, .65f, .5f), .45f); skin.a = 1;
            bool guardian = idx == 4 || idx == 5;
            k.BoxT(V(0, 0, 0), .8f * s, .7f * s, .65f * s, .6f * s, .5f * s, Cl(.3f, .3f, .32f));
            float y0 = .5f * s;
            for (int sd = -1; sd <= 1; sd += 2) { k.Box(V(sd * .3f * s, y0 + .25f * s, -.1f * s), V(.34f * s, .5f * s, .55f * s), Cl(.18f, .16f, .15f)); k.Beam(V(sd * .3f * s, y0 + .45f * s, 0), V(sd * .3f * s, y0 + 1.4f * s, 0), .36f * s, .36f * s, Mul(acc, .8f)); }
            k.BoxT(V(0, y0 + .95f * s, 0), .58f * s, .42f * s, .5f * s, .34f * s, .75f * s, guardian ? Mul(acc, .9f) : armor);
            k.Box(V(0, y0 + 1.3f * s, -.4f * s), V(.5f * s, .75f * s, .06f * s), acc);
            k.BoxT(V(0, y0 + 1.7f * s, 0), .48f * s, .32f * s, .62f * s, .38f * s, .95f * s, guardian ? skin : armor);
            k.Box(V(0, y0 + 1.76f * s, 0), V(1.02f * s, .16f * s, .7f * s), Gold);
            if (!guardian) { k.Ellipsoid(V(0, y0 + 1.98f * s, -.36f * s), V(.2f * s, .18f * s, .08f * s), Gold, 6, 3); for (int sd = -1; sd <= 1; sd += 2) k.Disc(V(sd * .24f * s, y0 + 2.35f * s, -.4f * s), .15f * s, .15f * s, .05f * s, Gold, 10); }
            for (int sd = -1; sd <= 1; sd += 2) k.Ellipsoid(V(sd * .72f * s, y0 + 2.55f * s, 0), V(.3f * s, .22f * s, .32f * s), guardian ? skin : Gold, 8, 4);
            // 飘带
            for (int sd = -1; sd <= 1; sd += 2) k.Limb(acc, .1f * s, V(sd * .62f * s, y0 + 2.62f * s, .25f * s), V(sd * .95f * s, y0 + 1.8f * s, .45f * s), V(sd * .8f * s, y0 + .9f * s, .58f * s), V(sd * 1.0f * s, y0 + .2f * s, .5f * s));
            k.Prism(V(0, y0 + 2.62f * s, 0), .16f * s, .16f * s, .2f * s, 8, skin);
            // 头
            if (!dmg)
            {
                Vector3 hc = V(0, y0 + 3.02f * s, -.02f * s);
                k.Ellipsoid(hc, V(.28f * s, .33f * s, .29f * s), skin, 8, 5);
                for (int sd = -1; sd <= 1; sd += 2) { k.Box(hc + V(sd * .11f * s, .06f * s, -.26f * s), V(.11f * s, .07f * s, .03f * s), Cl(.95f, .92f, .85f)); k.Box(hc + V(sd * .11f * s, .06f * s, -.28f * s), V(.04f * s, .05f * s, .02f * s), Cl(.05f, .05f, .05f)); k.Box(hc + V(sd * .12f * s, .16f * s, -.26f * s), V(.14f * s, .04f * s, .03f * s), Cl(.08f, .06f, .06f), Quaternion.Euler(0, 0, -sd * 20)); }
                if (idx == 0 || idx == 3 || guardian) k.Ellipsoid(hc + V(0, -.25f * s, -.14f * s), V(.17f * s, .17f * s, .1f * s), Cl(.08f, .08f, .1f), 6, 3);
                k.Prism(hc + V(0, .2f * s, 0), .31f * s, .24f * s, .24f * s, 8, Gold);
                k.Box(hc + V(0, .55f * s, 0), V(.08f * s, .34f * s, .26f * s), acc);
                for (int sd = -1; sd <= 1; sd += 2) k.Box(hc + V(sd * .34f * s, .1f * s, .05f * s), V(.05f * s, .3f * s, .2f * s), Gold, Quaternion.Euler(0, 0, sd * 25));
            }
            else k.Ellipsoid(V(.9f * s, .25f * s, -.8f * s), V(.28f * s, .33f * s, .29f * s), skin, 8, 5);
            Vector3 shL = V(-.72f * s, y0 + 2.5f * s, 0), shR = V(.72f * s, y0 + 2.5f * s, 0); Color arm = guardian ? skin : armor; float aw = .26f * s;
            Action<Vector3, Vector3, Vector3> Arm = (sh, el, hd) => { k.Limb(arm, aw, sh, el, hd); k.Ellipsoid(hd, V(.12f * s, .12f * s, .12f * s), skin, 6, 3); };
            Vector3 hand;
            switch (idx)
            {
                case 0:
                    Arm(shR, V(.82f * s, y0 + 1.95f * s, -.25f * s), V(.25f * s, y0 + 1.9f * s, -.52f * s));
                    if (!dmg) Arm(shL, V(-.85f * s, y0 + 2.15f * s, -.25f * s), V(-.4f * s, y0 + 2.62f * s, -.5f * s));
                    k.Push(V(0, y0 + 2.15f * s, -.6f * s), Quaternion.Euler(0, 0, 35));
                    k.Ellipsoid(V(0, -.25f * s, 0), V(.32f * s, .45f * s, .1f * s), Cl(.5f, .3f, .15f), 8, 5); k.Beam(V(0, .1f * s, 0), V(0, .78f * s, 0), .1f * s, .06f * s, Cl(.35f, .2f, .1f)); k.Box(V(0, .82f * s, 0), V(.16f * s, .16f * s, .08f * s), Cl(.35f, .2f, .1f), Quaternion.Euler(0, 0, -30));
                    k.Pop(); break;
                case 1:
                    hand = V(.45f * s, y0 + 2.1f * s, -.55f * s); Arm(shR, V(.85f * s, y0 + 2.0f * s, -.2f * s), hand);
                    k.Beam(hand + V(0, .1f * s, 0), hand + V(-.3f * s, 1.85f * s, -.12f * s), .1f * s, .04f * s, Cl(.75f, .78f, .82f)); k.Box(hand + V(0, .12f * s, 0), V(.34f * s, .06f * s, .1f * s), Gold, Quaternion.Euler(0, 0, 10)); k.Box(hand + V(.02f * s, -.1f * s, 0), V(.08f * s, .2f * s, .08f * s), Gold);
                    if (!dmg) Arm(shL, V(-.95f * s, y0 + 1.95f * s, .05f * s), V(-.55f * s, y0 + 1.78f * s, -.2f * s));
                    break;
                case 2:
                    Arm(shR, V(.85f * s, y0 + 1.95f * s, -.15f * s), V(.55f * s, y0 + 2.3f * s, -.5f * s));
                    if (!dmg) { hand = V(-.45f * s, y0 + 2.25f * s, -.55f * s); Arm(shL, V(-.85f * s, y0 + 2.0f * s, -.2f * s), hand); int sb = k.Sub; k.Sub = 1; k.Ellipsoid(hand + V(0, .16f * s, -.04f * s), V(.12f * s, .12f * s, .12f * s), Cl(.9f, .95f, 1f), 6, 4); k.Sub = sb; Glow(c.T, k.ToLocal(hand + V(0, .16f * s, -.04f * s)), .8f * s, new Color(.6f, .8f, 1f, .5f)); }
                    k.Limb(Cl(.25f, .5f, .3f), .14f * s, V(.95f * s, y0 + 1.5f * s, -.05f * s), V(.82f * s, y0 + 1.95f * s, -.42f * s), V(.55f * s, y0 + 2.2f * s, -.62f * s), V(.32f * s, y0 + 2.5f * s, -.5f * s), V(.22f * s, y0 + 2.78f * s, -.62f * s), V(.06f * s, y0 + 2.95f * s, -.66f * s));
                    k.Ellipsoid(V(.0f, y0 + 3.0f * s, -.72f * s), V(.13f * s, .1f * s, .16f * s), Cl(.25f, .5f, .3f), 6, 3); k.Box(V(-.04f * s, y0 + 2.97f * s, -.9f * s), V(.03f * s, .02f * s, .14f * s), Cl(.8f, .1f, .1f));
                    break;
                case 3:
                    hand = V(.62f * s, y0 + 2.75f * s, -.35f * s); Arm(shR, V(.9f * s, y0 + 2.3f * s, -.1f * s), hand);
                    k.Beam(V(.62f * s, y0 + 1.2f * s, -.35f * s), V(.62f * s, y0 + 3.95f * s, -.35f * s), .07f * s, .07f * s, Gold);
                    k.Prism(V(.62f * s, y0 + 3.0f * s, -.35f * s), .4f * s, .32f * s, .62f * s, 8, acc); k.Prism(V(.62f * s, y0 + 3.62f * s, -.35f * s), .32f * s, .05f * s, .35f * s, 8, Gold); k.Prism(V(.62f * s, y0 + 2.92f * s, -.35f * s), .44f * s, .44f * s, .1f * s, 8, Gold);
                    if (!dmg) { hand = V(-.5f * s, y0 + 2.15f * s, -.5f * s); Arm(shL, V(-.85f * s, y0 + 2.0f * s, -.2f * s), hand); k.Ellipsoid(hand + V(0, .14f * s, -.08f * s), V(.12f * s, .18f * s, .12f * s), Cl(.75f, .75f, .78f), 6, 4); }
                    break;
                case 4:
                case 5:
                    hand = V(.6f * s, y0 + 3.1f * s, -.3f * s); Arm(shR, V(1.0f * s, y0 + 2.7f * s, -.1f * s), hand);
                    k.Beam(hand + V(0, -.3f * s, 0), hand + V(0, .35f * s, 0), .09f * s, .09f * s, Gold); k.Ellipsoid(hand + V(0, -.35f * s, 0), V(.1f * s, .12f * s, .1f * s), Gold, 6, 3); k.Ellipsoid(hand + V(0, .4f * s, 0), V(.1f * s, .12f * s, .1f * s), Gold, 6, 3);
                    if (!dmg) Arm(shL, V(-.95f * s, y0 + 1.9f * s, -.1f * s), V(-.75f * s, y0 + 1.35f * s, -.3f * s));
                    break;
                default:
                    Arm(shR, V(.85f * s, y0 + 1.8f * s, 0), V(.75f * s, y0 + 1.2f * s, -.15f * s));
                    if (!dmg) Arm(shL, V(-.85f * s, y0 + 1.8f * s, 0), V(-.75f * s, y0 + 1.2f * s, -.15f * s));
                    break;
            }
        }

        static void EarthGod(Ctx c, float H)
        {
            var k = c.K; float s = H / 1.6f; Color robe = Cl(.45f, .3f, .2f), skin = Cl(.85f, .68f, .5f);
            k.Box(V(0, .2f * s, 0), V(.8f * s, .4f * s, .6f * s), WoodD);
            k.Ellipsoid(V(0, .55f * s, -.1f * s), V(.42f * s, .2f * s, .38f * s), robe, 8, 4);
            k.Ellipsoid(V(0, .85f * s, 0), V(.32f * s, .38f * s, .26f * s), robe, 8, 4);
            k.Ellipsoid(V(0, 1.32f * s, -.02f * s), V(.18f * s, .2f * s, .18f * s), skin, 8, 4);
            k.Ellipsoid(V(0, 1.18f * s, -.12f * s), V(.14f * s, .2f * s, .08f * s), Cl(.92f, .92f, .9f), 6, 3);
            k.Prism(V(0, 1.45f * s, 0), .17f * s, .15f * s, .14f * s, 8, Cl(.12f, .12f, .14f));
            k.Beam(V(.38f * s, 0, -.25f * s), V(.4f * s, 1.5f * s, -.25f * s), .05f * s, .05f * s, Cl(.45f, .32f, .2f));
            k.Limb(robe, .12f * s, V(.3f * s, 1.0f * s, 0), V(.38f * s, .8f * s, -.22f * s));
        }

        /// <summary>心灯: 莲座灯台 + 发光灯焰(半毁时灯焰变弱)。</summary>
        static void LampKind(Ctx c)
        {
            var k = c.K; bool dmg = c.Dmg; Color bronze = Cl(.55f, .4f, .2f); float s = Mathf.Max(.6f, c.S.H) / 1.9f;
            if (FabaoModels.Lamp(c.T, s, dmg)) { float f0 = dmg ? .55f : 1f; Glow(c.T, k.ToLocal(V(0, 1.6f * s, 0)), 3.2f * s * f0, new Color(1f, .6f, .25f, .4f), true); return; }      // 法宝精模心灯(FabaoModels.cs)
            k.Prism(V(0, 0, 0), .58f * s, .52f * s, .15f * s, 6, Cl(.3f, .28f, .27f));
            k.Prism(V(0, .15f * s, 0), .38f * s, .24f * s, .28f * s, 6, bronze);
            k.Prism(V(0, .43f * s, 0), .09f * s, .09f * s, .65f * s, 6, bronze);
            k.Ellipsoid(V(0, .8f * s, 0), V(.16f * s, .1f * s, .16f * s), Gold, 6, 3);
            k.Prism(V(0, 1.06f * s, 0), .12f * s, .2f * s, .14f * s, 6, bronze);
            k.Prism(V(0, 1.2f * s, 0), .2f * s, .45f * s, .22f * s, 10, Gold);
            for (int i = 0; i < 10; i++)
            {
                if (dmg && i % 3 == 0) continue; float a = i * Mathf.PI * 2 / 10; var dir = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                k.Box(dir * .45f * s + V(0, 1.36f * s, 0), V(.22f * s, .3f * s, .05f * s), i % 2 == 0 ? Gold : Cl(.9f, .55f, .45f), Quaternion.LookRotation(dir) * Quaternion.Euler(30, 0, 0));
            }
            k.Prism(V(0, 1.42f * s, 0), .4f * s, .42f * s, .05f * s, 12, GoldDark);
            k.Prism(V(0, 1.47f * s, 0), .34f * s, .34f * s, .01f * s, 12, Cl(.3f, .2f, .08f));
            k.Beam(V(0, 1.47f * s, 0), V(0, 1.58f * s, 0), .03f * s, .03f * s, Cl(.1f, .08f, .06f));
            if (dmg) { k.Beam(V(-.3f * s, 1.25f * s, -.35f * s), V(.1f * s, 1.42f * s, -.42f * s), .03f * s, .02f * s, Cl(.15f, .1f, .05f)); k.Box(V(.5f * s, .05f * s, -.3f * s), V(.18f * s, .06f * s, .12f * s), Gold, Quaternion.Euler(0, 40, 0)); }
            float f = dmg ? .55f : 1f; int sb = k.Sub; k.Sub = 1; k.Ellipsoid(V(0, 1.68f * s, 0), V(.07f, .17f, .07f) * s * f, Cl(1f, .86f, .5f), 6, 4); k.Sub = sb;
            Glow(c.T, k.ToLocal(V(0, 1.68f * s, 0)), .85f * s * f, new Color(1f, .82f, .45f, .95f), true);
            Glow(c.T, k.ToLocal(V(0, 1.6f * s, 0)), 3.2f * s * f, new Color(1f, .6f, .25f, .4f), true);
        }

        static void ShrineSolid(Ctx c)
        {
            var s = c.S; var k = c.K; string n = s.Name ?? "";
            if (n.Contains("坟"))
            {   // 坟冢: 土丘 + 墓碑 + 纸钱/供碗
                float hw0 = Mathf.Max(.6f, s.W * .5f), hd0 = Mathf.Max(.8f, s.D * .5f);
                k.Ellipsoid(V(0, 0, 0), V(hw0, Mathf.Max(.5f, s.H) * .9f, hd0), Cl(.32f, .28f, .22f), 8, 4);
                k.Ellipsoid(V(0, .2f, 0), V(hw0 * .9f, Mathf.Max(.5f, s.H) * .8f, hd0 * .9f), Cl(.26f, .3f, .2f), 8, 4);
                k.Push(V(0, 0, -hd0 - .25f), c.RV.Next(3) == 0 ? Quaternion.Euler(-12, 0, 8) : Quaternion.identity);
                k.Box(V(0, .1f, 0), V(.9f, .2f, .5f), Cl(.4f, .4f, .4f)); k.Box(V(0, .7f, 0), V(.6f, 1.1f, .16f), Cl(.5f, .5f, .48f));
                k.Pop();
                k.Prism(V(.4f, 0, -hd0 - .7f), .16f, .2f, .12f, 8, Cl(.75f, .72f, .65f));
                for (int i = 0; i < 4; i++) k.Box(V(c.F(-1, 1), .02f, -hd0 - c.F(.5f, 1.5f)), V(.14f, .01f, .14f), Cl(.85f, .82f, .7f), Quaternion.Euler(0, c.F(0, 90), 0));
                return;
            }
            if (n.Contains("炉"))
            {
                Color bronze = Cl(.3f, .33f, .26f); float sc = Mathf.Max(1.2f, s.H) / 2.4f;
                k.BoxT(V(0, 0, 0), 1.25f * sc, 1.25f * sc, 1.08f * sc, 1.08f * sc, .35f * sc, TPlinth);
                for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2 / 3 + Mathf.PI / 2; k.Prism(V(Mathf.Cos(a) * .62f * sc, .35f * sc, Mathf.Sin(a) * .62f * sc), .14f * sc, .1f * sc, .5f * sc, 6, bronze); }
                k.Prism(V(0, .75f * sc, 0), .62f * sc, .95f * sc, .45f * sc, 12, bronze); k.Prism(V(0, 1.2f * sc, 0), .95f * sc, .82f * sc, .3f * sc, 12, bronze);
                k.Prism(V(0, 1.5f * sc, 0), .88f * sc, .88f * sc, .08f * sc, 12, Mul(Gold, .7f), 0, 1, 1, false);
                for (int sd = -1; sd <= 1; sd += 2) k.Box(V(sd * 1.0f * sc, 1.62f * sc, 0), V(.12f * sc, .5f * sc, .38f * sc), bronze);
                int sb = k.Sub; k.Sub = 1; k.Prism(V(0, 1.5f * sc, 0), .8f * sc, .8f * sc, .03f * sc, 12, Cl(1f, .45f, .15f)); k.Sub = sb;
                for (int i = -1; i <= 1; i++) k.Beam(V(i * .2f * sc, 1.52f * sc, 0), V(i * .25f * sc, 1.95f * sc, .05f * sc), .03f, .03f, Cl(.6f, .45f, .25f));
                k.Push(V(0, 1.68f * sc, 0), c.Dmg ? Quaternion.Euler(18, 0, 10) : Quaternion.identity);
                for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + Mathf.PI / 4; k.Box(V(Mathf.Cos(a) * .55f * sc, .18f * sc, Mathf.Sin(a) * .55f * sc), V(.1f * sc, .36f * sc, .1f * sc), bronze); }
                k.Roof(V(0, .36f * sc, 0), .9f * sc, .9f * sc, .55f * sc, RoofStyle.Pyramid, bronze, Mul(bronze, .8f), Mul(bronze, .7f), .25f * sc);
                k.Pop();
                Glow(c.T, V(0, 1.7f * sc, 0), 2.4f * sc, new Color(1f, .45f, .15f, .35f), true);
                Smoke(c.T, V(0, 2.3f * sc, 0), .7f, true);
                return;
            }
            // 灵塔(小石塔)
            Color st = Cl(.58f, .57f, .53f), moss = Cl(.38f, .44f, .34f); float h = Mathf.Max(2f, s.H), w = Mathf.Max(1f, Mathf.Min(s.W, s.D)) * .5f;
            k.BoxT(V(0, 0, 0), w, w, w * .9f, w * .9f, h * .1f, Mul(st, .85f));
            k.Prism(V(0, h * .1f, 0), w * .72f, w * .7f, h * .08f, 8, st, Mathf.PI / 8);
            k.Prism(V(0, h * .18f, 0), w * .56f, w * .52f, h * .3f, 8, Color.Lerp(st, moss, (float)c.RV.NextDouble() * .4f), Mathf.PI / 8);
            int tiers = c.Dmg ? 1 : 3;
            for (int i = 0; i < tiers; i++) { float y = h * (.48f + i * .12f); k.Prism(V(0, y, 0), w * (.85f - i * .14f), w * (.8f - i * .14f), h * .035f, 8, Mul(st, .9f), Mathf.PI / 8); k.Prism(V(0, y + h * .035f, 0), w * (.45f - i * .08f), w * (.42f - i * .08f), h * .085f, 8, st, Mathf.PI / 8); }
            if (!c.Dmg) { k.Ellipsoid(V(0, h * .88f, 0), V(w * .3f, h * .06f, w * .3f), st, 8, 4); k.Prism(V(0, h * .92f, 0), w * .08f, w * .03f, h * .08f, 6, Mul(st, .8f)); }
            else for (int i = 0; i < 4; i++) k.Box(V(c.F(-w * 2, w * 2), .15f, c.F(-w * 2, w * 2)), Vector3.one * c.F(.2f, .45f), st, Quaternion.Euler(c.F(0, 40), c.F(0, 90), 0));
            int sb2 = k.Sub; k.Sub = 1; k.Box(V(0, h * .32f, -w * .55f), V(w * .25f, h * .1f, .03f), Cl(1f, .7f, .35f)); k.Sub = sb2;
        }

        // ================================================================ 倒塌
        static void Destroyed(Ctx c)
        {
            var s = c.S; var k = c.K; k.Soot = c.Temple ? .1f : .45f;
            switch (s.Kind)
            {
                case StructureKind.Tree:
                    {
                        float H = Mathf.Max(3f, s.H); Color bark = Cl(.26f, .19f, .14f);
                        k.Prism(V(0, 0, 0), H * .07f, H * .06f, H * .12f, 7, bark); k.Box(V(0, H * .12f, 0), V(H * .1f, .06f, H * .1f), Cl(.6f, .5f, .35f));
                        float a = c.F(0, 360); var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                        k.Beam(V(0, .35f, 0) + dir * .4f, V(0, .45f, 0) + dir * H * .8f, H * .09f, H * .09f, bark);
                        for (int i = 0; i < 3; i++) k.Ellipsoid(dir * H * (.6f + i * .12f) + V(c.F(-1, 1), .5f, c.F(-1, 1)), V(H * .14f, H * .08f, H * .14f), (s.Name ?? "").Contains("柏") ? Cl(.07f, .2f, .15f) : Cl(.2f, .26f, .14f), 6, 3);
                        return;
                    }
                case StructureKind.Statue:
                    {
                        float hw = Mathf.Max(.6f, s.W * .45f); k.Prism(V(0, 0, 0), hw, hw * .95f, Mathf.Min(.8f, s.H * .15f), 8, StoneD, Mathf.PI / 8);
                        for (int i = 0; i < 14; i++) k.Box(V(c.F(-hw * 1.3f, hw * 1.3f), c.F(.1f, .9f), c.F(-hw * 1.3f, hw * 1.3f)), Vector3.one * c.F(.25f, .7f) * Mathf.Max(.6f, s.H / 5f), i % 3 == 0 ? Robe : Gold, Quaternion.Euler(c.F(0, 90), c.F(0, 90), c.F(0, 90)));
                        k.Ellipsoid(V(hw * .9f, .4f, -hw), V(.45f, .52f, .45f) * Mathf.Max(.5f, s.H / 6f), Gold, 8, 5);
                        return;
                    }
                case StructureKind.Lamp:
                    {
                        Color bronze = Cl(.55f, .4f, .2f);
                        k.Prism(V(0, 0, 0), .58f, .52f, .15f, 6, Cl(.3f, .28f, .27f)); k.Prism(V(0, .15f, 0), .38f, .24f, .28f, 6, bronze); k.Prism(V(0, .43f, 0), .09f, .07f, .3f, 6, bronze);
                        k.Beam(V(.15f, .1f, -.2f), V(.75f, .1f, -.5f), .12f, .12f, bronze);
                        k.Push(V(-.6f, .2f, -.4f), Quaternion.Euler(70, 20, 0)); k.Prism(V(0, 0, 0), .2f, .45f, .22f, 10, Gold); k.Pop();
                        for (int i = 0; i < 7; i++) k.Box(V(c.F(-1, 1), .03f, c.F(-1, 1)), V(.2f, .05f, .12f), i % 2 == 0 ? Gold : Cl(.9f, .55f, .45f), Quaternion.Euler(0, c.F(0, 180), 0));
                        int sb = k.Sub; k.Sub = 1; k.Box(V(-.5f, .03f, -.2f), V(.06f, .03f, .06f), Cl(1f, .5f, .2f)); k.Sub = sb;
                        return;
                    }
                case StructureKind.Stall:
                    for (int i = 0; i < 6; i++) k.Box(V(c.F(-1.5f, 1.5f), c.F(.05f, .3f), c.F(-1f, 1f)), V(c.F(.8f, 2f), .06f, c.F(.15f, .3f)), Wood, Quaternion.Euler(c.F(-15, 15), c.F(0, 180), c.F(-15, 15)));
                    return;
                case StructureKind.Wall:
                    if (Mathf.Min(s.W, s.D) >= 2.2f)
                    {
                        bool ax = s.W >= s.D; float len = ax ? s.W : s.D; k.Push(Vector3.zero, ax ? Quaternion.identity : Quaternion.Euler(0, 90, 0));
                        for (int i = 0; i < 6; i++) { float x = Mathf.Lerp(-len * .42f, len * .42f, i / 5f); k.BoxT(V(x, 0, 0), len * .09f, s.W * .0f + 2.2f, len * .06f, 1.2f, c.F(.8f, 1.6f), Mul(Brick, c.F(.8f, 1f))); }
                        for (int i = 0; i < 16; i++) k.Box(V(c.F(-len * .45f, len * .45f), c.F(.2f, 1.3f), c.F(-2.5f, 2.5f)), Vector3.one * c.F(.4f, 1.1f), Mul(Brick, c.F(.75f, 1f)), Quaternion.Euler(c.F(0, 40), c.F(0, 90), c.F(0, 40)));
                        k.Pop(); return;
                    }
                    break;
            }
            Rubble(c, Mathf.Max(.5f, s.W * .42f), Mathf.Max(.5f, s.D * .42f), 1.2f);
        }

        /// <summary>瓦砾堆: 起伏的土丘 + 碎砖碎瓦 + 断梁 + 残墙根 + 四周散落的瓦片。高度约 h(与 SetDestroyedBox 的 1.2 一致)。</summary>
        static void Rubble(Ctx c, float hw, float hd, float h)
        {
            var k = c.K; var s = c.S; var sp = StyleFor(c); Color earth = Cl(.3f, .26f, .22f), wall = sp.Wall, roof = sp.Roof, wood = Mul(sp.Beam, .9f), pl = sp.Plinth;
            int n = 8; var hs = new float[(n + 1) * (n + 1)];
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                {
                    float nx = (i / (float)n) * 2 - 1, nz = (j / (float)n) * 2 - 1; float d = Mathf.Clamp01(1 - Mathf.Max(nx * nx, nz * nz) * .55f - (nx * nx + nz * nz) * .4f);
                    hs[j * (n + 1) + i] = (i == 0 || j == 0 || i == n || j == n) ? 0 : h * Mathf.Pow(d, .7f) * c.F(.75f, 1.1f);
                }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    float x0 = -hw + 2 * hw * i / n, x1 = -hw + 2 * hw * (i + 1) / n, z0 = -hd + 2 * hd * j / n, z1 = -hd + 2 * hd * (j + 1) / n;
                    Color col = Color.Lerp(earth, c.R.Next(3) == 0 ? roof : wall, c.F(.2f, .6f));
                    k.Quad(V(x0, hs[j * (n + 1) + i], z0), V(x1, hs[j * (n + 1) + i + 1], z0), V(x1, hs[(j + 1) * (n + 1) + i + 1], z1), V(x0, hs[(j + 1) * (n + 1) + i], z1), col, Vector3.up);
                }
            Func<float, float, float> Hat = (x, z) => { int i = Mathf.Clamp(Mathf.RoundToInt((x + hw) / (2 * hw) * n), 0, n), j = Mathf.Clamp(Mathf.RoundToInt((z + hd) / (2 * hd) * n), 0, n); return hs[j * (n + 1) + i]; };
            int nc = Mathf.Clamp(Mathf.RoundToInt(hw * hd * 1.3f), 10, 45);
            for (int i = 0; i < nc; i++)
            {
                float x = c.F(-hw * .9f, hw * .9f), z = c.F(-hd * .9f, hd * .9f); int t = c.R.Next(4);
                Vector3 sz = t == 0 ? V(c.F(.5f, 1f), .1f, c.F(.4f, .8f)) : V(c.F(.3f, .9f), c.F(.25f, .6f), c.F(.3f, .7f));
                k.Box(V(x, Hat(x, z) + sz.y * .3f, z), sz, Mul(t == 0 ? roof : t == 1 ? pl : wall, c.F(.75f, 1.05f)), Quaternion.Euler(c.F(-30, 30), c.F(0, 180), c.F(-30, 30)));
            }
            int nb = 2 + c.R.Next(3);
            for (int i = 0; i < nb; i++)
            {
                float len = c.F(1.5f, Mathf.Max(2f, Mathf.Min(hw, hd) * 2f)); float a = c.F(0, Mathf.PI * 2); Vector3 a0 = V(c.F(-hw * .6f, hw * .6f), 0, c.F(-hd * .6f, hd * .6f)); a0.y = Hat(a0.x, a0.z) * .7f;
                Vector3 a1 = a0 + V(Mathf.Cos(a) * len, c.F(.3f, 1.4f), Mathf.Sin(a) * len);
                k.Beam(a0, a1, .26f, .26f, wood);
            }
            if (sp.Columns) for (int i = 0; i < 2; i++) k.Prism(V(c.F(-hw, hw), 0, c.F(-hd, hd) > 0 ? hd : -hd), .22f, .2f, c.F(.5f, 1.4f), 8, sp.Col);
            if (hw > 1.4f && s.Kind != StructureKind.Statue)
            {
                float ow = s.W * .5f - .25f, od = s.D * .5f - .25f; int corner = c.R.Next(4); float sx = corner % 2 == 0 ? -1 : 1, sz2 = corner < 2 ? -1 : 1;
                k.Box(V(sx * (ow - .6f), .6f, sz2 * od), V(c.F(1.2f, 2.4f), c.F(.8f, 1.5f), .5f), wall); k.Box(V(sx * ow, .5f, sz2 * (od - .6f)), V(.5f, c.F(.6f, 1.3f), c.F(1f, 2f)), wall);
            }
            Scatter(c, hw / .84f + 1.6f, hd / .84f + 1.6f, Mathf.Clamp(Mathf.RoundToInt(hw * 3), 6, 22), roof, .1f, hw * .8f, hd * .8f);
        }

        // ================================================================ 特效: 倒塌 / 受击
        static Color ChipColor(Structure s, bool temple, int i)
        {
            switch (s.Kind)
            {
                case StructureKind.Statue: case StructureKind.Lamp: return i % 2 == 0 ? Gold : Robe;
                case StructureKind.Tree: return i % 2 == 0 ? Cl(.26f, .19f, .14f) : Cl(.14f, .3f, .17f);
                case StructureKind.Wall: case StructureKind.Gate: case StructureKind.CornerTower: return temple && s.Kind != StructureKind.CornerTower ? (i % 2 == 0 ? TRed : TRoof) : Brick;
            }
            if (temple) return i % 3 == 0 ? TRoof : i % 3 == 1 ? TRed : TCol;
            return i % 3 == 0 ? RoofsTown[0] : i % 3 == 1 ? WallsWhite[0] : BeamWood;
        }
        /// <summary>倒塌/半毁: 一团尘土 + 飞散的碎块。</summary>
        public static void Collapse(Structure s, GameObject go, bool destroyed)
        {
            if (go == null || !Application.isPlaying) return;
            var d = KitDebris.Get(); if (d == null) return; Entry e; bool temple = _views.TryGetValue(s.Id, out e) ? e.Temple : TempleContext;
            var tr = go.transform; Vector3 c0 = tr.position; var rot = tr.rotation; float W = Mathf.Max(1, s.W), D = Mathf.Max(1, s.D), H = Mathf.Max(1, s.H);
            int nd = destroyed ? Mathf.Clamp(Mathf.RoundToInt(W * D / 4), 18, 60) : 12; Color dust = new Color(.42f, .38f, .34f, .5f);
            for (int i = 0; i < nd; i++)
            {
                var l = V(UnityEngine.Random.Range(-W * .5f, W * .5f), UnityEngine.Random.Range(0, H * (destroyed ? .6f : .3f)) + (destroyed ? 0 : H * .7f), UnityEngine.Random.Range(-D * .5f, D * .5f));
                var v = V(l.x, 0, l.z).normalized * UnityEngine.Random.Range(.5f, 2.5f) + Vector3.up * UnityEngine.Random.Range(.3f, 1.8f);
                d.Dust(c0 + rot * l, rot * v, UnityEngine.Random.Range(2.5f, 5.5f) * (destroyed ? 1 : .6f), dust, UnityEngine.Random.Range(2f, 3.6f));
            }
            int nc = destroyed ? Mathf.Clamp(Mathf.RoundToInt(W * D / 6), 10, 28) : 8;
            for (int i = 0; i < nc; i++)
            {
                var l = V(UnityEngine.Random.Range(-W * .5f, W * .5f), H * UnityEngine.Random.Range(.6f, 1.05f), UnityEngine.Random.Range(-D * .5f, D * .5f));
                var v = V(l.x, 0, l.z).normalized * UnityEngine.Random.Range(2f, 6f) + Vector3.up * UnityEngine.Random.Range(2f, 6f);
                d.Chunk(c0 + rot * l, rot * v, UnityEngine.Random.Range(.25f, .7f), ChipColor(s, temple, i), UnityEngine.Random.Range(1.5f, 2.8f));
            }
        }
        /// <summary>受击: 命中点冒几块碎屑 + 一小团尘。</summary>
        public static void Hit(Structure s, Vec3 at)
        {
            if (s == null || !Application.isPlaying) return;
            var d = KitDebris.Get(); if (d == null) return; Entry e; bool temple = _views.TryGetValue(s.Id, out e) ? e.Temple : TempleContext;
            var p = U.V(at); int n = 3 + UnityEngine.Random.Range(0, 3);
            for (int i = 0; i < n; i++) d.Chunk(p, UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(2f, 5f) + Vector3.up * 2.5f, UnityEngine.Random.Range(.1f, .26f), ChipColor(s, temple, i), UnityEngine.Random.Range(.8f, 1.4f));
            d.Dust(p, UnityEngine.Random.onUnitSphere * .6f, UnityEngine.Random.Range(1f, 1.8f), new Color(.5f, .46f, .42f, .45f), 1.2f);
        }
    }

    /// <summary>碎块与尘土池(每个场景一个)。</summary>
    public class KitDebris : MonoBehaviour
    {
        const int N = 180;
        Transform[] _c; MeshRenderer[] _r; Vector3[] _v, _av; float[] _life, _life0, _size; int _next; ParticleSystem _ps;
        static KitDebris _inst; static Mesh _cube; static readonly Dictionary<int, Material> _mats = new Dictionary<int, Material>();
        public static KitDebris Get()
        {
            if (_inst != null) return _inst;
            var g = new GameObject("TownKitDebris"); if (TownKit.SceneRoot != null) g.transform.SetParent(TownKit.SceneRoot, false);
            _inst = g.AddComponent<KitDebris>(); _inst.Init(); return _inst;
        }
        static Material MatFor(Color c)
        {
            int key = ((int)(c.r * 31) << 10) | ((int)(c.g * 31) << 5) | (int)(c.b * 31); Material m;
            if (!_mats.TryGetValue(key, out m) || m == null) { m = Mats.Toon(c, .3f); m.enableInstancing = true; _mats[key] = m; }
            return m;
        }
        void Init()
        {
            if (_cube == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = tmp.GetComponent<MeshFilter>().sharedMesh; DestroyImmediate(tmp); }
            _c = new Transform[N]; _r = new MeshRenderer[N]; _v = new Vector3[N]; _av = new Vector3[N]; _life = new float[N]; _life0 = new float[N]; _size = new float[N];
            for (int i = 0; i < N; i++)
            {
                var g = new GameObject("chip"); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = _cube; _r[i] = g.AddComponent<MeshRenderer>(); _r[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _c[i] = g.transform; g.SetActive(false);
            }
            var pg = new GameObject("dust"); pg.transform.SetParent(transform, false); _ps = pg.AddComponent<ParticleSystem>(); _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main; main.loop = false; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 600; main.startSpeed = 0; main.gravityModifier = -.02f;
            var em = _ps.emission; em.enabled = false; var sh = _ps.shape; sh.enabled = false;
            var sz = _ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, .6f, 1, 1.7f));
            var col = _ps.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var lim = _ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = .4f; lim.dampen = .08f;
            var pr = pg.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = Mats.Glass(Color.white, true); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ps.Play();
        }
        public void Chunk(Vector3 p, Vector3 v, float size, Color c, float life)
        {
            int i = _next; _next = (_next + 1) % N;
            _c[i].position = p; _c[i].rotation = UnityEngine.Random.rotation; _c[i].localScale = new Vector3(size, size * UnityEngine.Random.Range(.4f, 1f), size * UnityEngine.Random.Range(.6f, 1.2f));
            _r[i].sharedMaterial = MatFor(c); _v[i] = v; _av[i] = UnityEngine.Random.insideUnitSphere * 540f; _life[i] = _life0[i] = life; _size[i] = size; _c[i].gameObject.SetActive(true);
        }
        public void Dust(Vector3 p, Vector3 v, float size, Color c, float life)
        {
            if (_ps == null) return; var ep = new ParticleSystem.EmitParams(); ep.position = p; ep.velocity = v; ep.startSize = size; ep.startColor = c; ep.startLifetime = life; ep.rotation = UnityEngine.Random.Range(0, 360f); _ps.Emit(ep, 1);
        }
        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < N; i++)
            {
                if (_life[i] <= 0) continue; _life[i] -= dt; var t = _c[i];
                if (_life[i] <= 0) { t.gameObject.SetActive(false); continue; }
                _v[i] += Vector3.down * 16f * dt; var p = t.position + _v[i] * dt; float floor = _size[i] * .3f;
                if (p.y < floor) { p.y = floor; _v[i] = new Vector3(_v[i].x * .55f, -_v[i].y * .3f, _v[i].z * .55f); _av[i] *= .6f; }
                t.position = p; t.Rotate(_av[i] * dt, Space.World);
                if (_life[i] < .35f) t.localScale *= Mathf.Max(0, 1 - dt / .35f * 1.5f);
            }
        }
    }

    /// <summary>倒塌时旧外观下沉、压扁, 然后销毁。</summary>
    public class KitSink : MonoBehaviour
    {
        public float Depth = 4f, Dur = 1.1f; public int Seed; float _t; Vector3 _p0; Quaternion _r0; Vector3 _tilt;
        void Start() { _p0 = transform.localPosition; _r0 = transform.localRotation; var r = new System.Random(Seed); _tilt = new Vector3((float)r.NextDouble() * 14 - 7, 0, (float)r.NextDouble() * 14 - 7); }
        void Update()
        {
            _t += Time.deltaTime; float u = Mathf.Clamp01(_t / Dur), e = u * u;
            transform.localPosition = _p0 + Vector3.down * Depth * e; transform.localRotation = _r0 * Quaternion.Euler(_tilt * e); transform.localScale = new Vector3(1 + .06f * e, 1 - .55f * e, 1 + .06f * e);
            if (u >= 1) TownKit.Kill(gameObject);
        }
    }

    /// <summary>灯焰/炉火的轻微闪动。</summary>
    public class KitFlicker : MonoBehaviour
    {
        Vector3 _s; float _ph;
        void Start() { _s = transform.localScale; _ph = UnityEngine.Random.value * 10f; }
        void Update() { float f = .86f + .16f * Mathf.PerlinNoise(_ph, Time.time * 3f) + .04f * Mathf.Sin(Time.time * 13f + _ph); transform.localScale = _s * f; }
    }
}
