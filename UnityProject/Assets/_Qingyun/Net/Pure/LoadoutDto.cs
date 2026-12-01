using System;
using System.Collections.Generic;

namespace Qingyun.Net.Wire
{
    /// <summary>Serializable form of a saved loadout (UnityEngine.JsonUtility friendly: public fields, no dictionaries).</summary>
    [Serializable]
    public class LoadoutDto
    {
        public string name = "";
        public bool blood;
        public int realm = 1, stage = 2, swords = 3, orbs;
        public bool guard, jade, qi, blink, wave, mist, pofog, palm;
        public List<string> gongfa = new List<string>();     // "wudu:2" ...
        public int aiSkill = 70;
        public bool aiSense = true;

        public static LoadoutDto From(string name, SeatConfig c)
        {
            LoadoutDto d = new LoadoutDto();
            Loadout l = c.Loadout;
            d.name = name; d.realm = l.Realm; d.stage = l.Stage; d.swords = l.Swords; d.orbs = l.Orbs;
            d.guard = l.Guard; d.jade = l.Jade; d.qi = l.Qi; d.blink = l.Blink;
            d.wave = l.Wave; d.mist = l.Mist; d.pofog = l.Pofog; d.palm = l.Palm; d.blood = l.Blood;
            for (int i = 0; i < l.Gongfa.Count; i++)
                d.gongfa.Add(Catalog.GongfaIds[l.Gongfa[i].Id] + ":" + l.Gongfa[i].Lv);
            d.aiSkill = c.AiSkill; d.aiSense = c.AiSense;
            return d;
        }

        /// <summary>Convert back; unknown gongfa ids are skipped. The result still has to pass LoadoutRules.Validate.</summary>
        public SeatConfig ToConfig()
        {
            SeatConfig c = new SeatConfig();
            c.Preset = SeatConfig.PresetCustom;
            Loadout l = c.Loadout;
            l.Realm = (byte)Math.Max(0, Math.Min(4, realm));
            l.Stage = (byte)Math.Max(0, Math.Min(3, stage));
            l.Swords = (byte)Math.Max(0, Math.Min(3, swords));
            l.Orbs = (byte)Math.Max(0, Math.Min(3, orbs));
            l.Guard = guard; l.Jade = jade; l.Qi = qi; l.Blink = blink;
            l.Wave = wave; l.Mist = mist; l.Pofog = pofog; l.Palm = palm; l.Blood = blood;
            l.Gongfa.Clear();
            if (gongfa != null)
            {
                for (int i = 0; i < gongfa.Count; i++)
                {
                    string[] p = (gongfa[i] ?? "").Split(':');
                    int idx = Catalog.GongfaIndex(p[0]);
                    int lv;
                    if (idx < 0 || p.Length < 2 || !int.TryParse(p[1], out lv)) continue;
                    l.Gongfa.Add(new GongfaLv(idx, Math.Max(1, Math.Min(Catalog.GongfaMaxLv, lv))));
                }
            }
            c.AiSkill = AiTier.Clamp(aiSkill);
            c.AiSense = aiSense;
            LoadoutRules.Normalize(l);
            return c;
        }
    }

    [Serializable]
    public class LoadoutLibraryDto
    {
        public List<LoadoutDto> items = new List<LoadoutDto>();

        public void Upsert(LoadoutDto d)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].name == d.name) { items[i] = d; return; }
            items.Add(d);
        }

        public bool Remove(string name)
        {
            for (int i = 0; i < items.Count; i++) if (items[i].name == name) { items.RemoveAt(i); return true; }
            return false;
        }
    }
}
