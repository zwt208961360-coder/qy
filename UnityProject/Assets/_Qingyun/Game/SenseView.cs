using System;
using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>
    /// 神识显示设置(策划 2026-12-06): 人一多就卡, 所以默认凡人不进神识显示(可在标题页 / F2 面板打开);
    /// 神识里不画对方气血法力, 只高亮范围内敌方轮廓、显示名字; F2 开发者视角才画气血 / 法力 / 真气条。
    /// 只管画面, 不影响 Core 里神识的规则(AI、锁定照旧)。存 PlayerPrefs。
    /// </summary>
    public static class SenseView
    {
        const string KeyMortals = "qy.sense.mortals", KeyDev = "qy.sense.dev";
        static bool _loaded, _mortals, _dev;

        static void Load()
        {
            if (_loaded) return; _loaded = true;
            try { _mortals = PlayerPrefs.GetInt(KeyMortals, 0) > 0; _dev = PlayerPrefs.GetInt(KeyDev, 0) > 0; } catch (Exception) { }
        }

        /// <summary>神识里显示凡人(默认关)。</summary>
        public static bool Mortals { get { Load(); return _mortals; } set { Load(); _mortals = value; Save(KeyMortals, value); } }

        /// <summary>开发者视角: 神识里画气血 / 法力 / 真气条(默认关; F2 面板里开)。</summary>
        public static bool Dev { get { Load(); return _dev; } set { Load(); _dev = value; Save(KeyDev, value); } }

        /// <summary>F2 面板开着(GameApp 每帧写)。开着时也算开发者视角。</summary>
        public static bool PanelOpen;

        /// <summary>画气血 / 法力 / 真气条: 只在开发者视角(F2)。神识里和头顶名牌都按这个。</summary>
        public static bool Bars => Dev || PanelOpen;

        static void Save(string k, bool v) { try { PlayerPrefs.SetInt(k, v ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { } }

        /// <summary>这个人在神识里显示: 凡人(境界 0)只在打开「神识显示凡人」时显示。</summary>
        public static bool Shows(Qingyun.Core.Actor a) => a != null && (a.Realm > 0 || Mortals);
    }
}
