using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    public enum StepType { Dialogue, Fight, Scene, Fn, End, End2, End3 }

    public sealed class StoryStep
    {
        public StepType Type; public List<DialogueLine> Lines; public string Arg; public Action Fn;
    }

    /// <summary>
    /// 剧情步骤机(game.js STORY / STORY2 + nextStep): 对白 → 战斗 → 对白 → … → 结束。
    /// UI 层订阅 ShowDialogue, 对白说完调用 DialogueFinished(); 战斗胜利由 Sim.OnFightWon 自动推进。
    /// </summary>
    public sealed class StoryRunner
    {
        readonly Sim _sim; public List<StoryStep> Steps; public int Step;
        public Action<List<DialogueLine>> ShowDialogue;
        public Action OnEnd, OnEnd2, OnEnd3;
        /// <summary>非空时, 战斗步骤交给 UI 询问: (战斗类型, 迎战, 跳过战斗)。</summary>
        public Action<string, Action, Action> BeforeFight;

        public StoryRunner(Sim sim) { _sim = sim; sim.OnFightWon = NextStep; }

        public static List<StoryStep> Chapter1(StoryLines L1) => new List<StoryStep>
        {
            new StoryStep { Type = StepType.Dialogue, Lines = L1.Section("intro") },
            new StoryStep { Type = StepType.Fight, Arg = "puppet" },
            new StoryStep { Type = StepType.Dialogue, Lines = L1.Section("after_puppet") },
            new StoryStep { Type = StepType.Fight, Arg = "zhaoling" },
            new StoryStep { Type = StepType.Dialogue, Lines = L1.Section("after_zhaoling") },
            new StoryStep { Type = StepType.End },
        };

        public List<StoryStep> Chapter2(StoryLines L2) => new List<StoryStep>
        {
            new StoryStep { Type = StepType.Scene, Arg = "cloud" },
            new StoryStep { Type = StepType.Dialogue, Lines = L2.Section("ch2_intro") },
            new StoryStep { Type = StepType.Fight, Arg = "cloudgroup" },
            new StoryStep { Type = StepType.Dialogue, Lines = L2.Section("ch2_end") },
            new StoryStep { Type = StepType.Fn, Fn = () => { var P = _sim.Player; _sim.LevelGongfa(P, "qingyun", 1); } },
            new StoryStep { Type = StepType.End2 },
        };

        public List<StoryStep> Chapter3(StoryLines L3) => new List<StoryStep>
        {
            new StoryStep { Type = StepType.Scene, Arg = "mortal_town" },
            new StoryStep { Type = StepType.Dialogue, Lines = L3.Section("town_intro") },
            new StoryStep { Type = StepType.Fight, Arg = "town_blood_pit" },
            new StoryStep { Type = StepType.Dialogue, Lines = L3.Section("town_end") },
            new StoryStep { Type = StepType.End3 },
        };

        public void StartChapter3(StoryLines L3)
        {
            var P = _sim.Player; Steps = Chapter3(L3); Step = 0; _sim.Sandbox = false;
            P.Realm = 2; P.Stage = 0; if (P.Gongfa.FindIndex(x => x.Id == "guanwei") < 0) P.Gongfa.Add(new GongfaLv("guanwei", 1)); _sim.Assist = true;      // 第三章起主角已会神识, 进场即开
            _sim.RemoveEnemies(); _sim.ApplyRealm(P); P.Hp = P.MaxHp; P.Ling = P.MaxLing; NextStep();
        }

        /// <summary>第一章开场: 仅装备青云心法1, 筑基初期</summary>
        public void StartChapter1(StoryLines L1)
        {
            var P = _sim.Player; Steps = Chapter1(L1); Step = 0;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 1) }; P.Realm = Tuning.R_JIDI; P.Stage = 0;
            _sim.RemoveEnemies(); if (_sim.Env.Kind != "plaza") _sim.LoadScene("plaza"); _sim.ResetActor(P); _sim.ApplyRealm(P); NextStep();
        }

        /// <summary>第二章开场: 筑基后期 + 青云心法2 + 观微诀1, 无聚云</summary>
        public void StartChapter2(StoryLines L2)
        {
            var P = _sim.Player; Steps = Chapter2(L2); Step = 0; _sim.Sandbox = false;
            int q = P.Gongfa.FindIndex(x => x.Id == "qingyun"); if (q < 0) P.Gongfa.Add(new GongfaLv("qingyun", 2)); else if (P.Gongfa[q].Lv < 2) P.Gongfa[q] = new GongfaLv("qingyun", 2);
            P.Realm = Tuning.R_JIDI; P.Stage = 2;
            _sim.RemoveEnemies(); _sim.ApplyRealm(P); P.Hp = P.MaxHp; P.Ling = P.MaxLing; NextStep();
        }

        public void DialogueFinished() => NextStep();

        public void NextStep()
        {
            if (Steps == null || Step >= Steps.Count) return;
            var st = Steps[Step++];
            switch (st.Type)
            {
                case StepType.Dialogue:
                    if (st.Lines == null || st.Lines.Count == 0) { NextStep(); return; }
                    _sim.Mode = GameMode.Dialogue; ShowDialogue?.Invoke(st.Lines); break;
                case StepType.Fight:
                    if (BeforeFight != null) { string k = st.Arg; _sim.Mode = GameMode.Dialogue; BeforeFight(k, () => _sim.StartFight(k), NextStep); }
                    else _sim.StartFight(st.Arg);
                    break;
                case StepType.Scene: _sim.LoadScene(st.Arg); NextStep(); break;
                case StepType.Fn: st.Fn?.Invoke(); NextStep(); break;
                case StepType.End: OnEnd?.Invoke(); break;
                case StepType.End2: OnEnd2?.Invoke(); break;
                case StepType.End3: OnEnd3?.Invoke(); break;
            }
        }
    }
}
