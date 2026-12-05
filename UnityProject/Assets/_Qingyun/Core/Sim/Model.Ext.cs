using System.Collections.Generic;

namespace Qingyun.Core
{
    // 并行开发约定(见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md): 新玩法需要的字段统一在这里声明, 各功能文件只读写自己的字段。

    public partial class Loadout
    {
        /// <summary>风雨楼: 飘摇(替代乾坤梭, E)、幽冥刺(替代剑气, R)。</summary>
        public bool Piaoyao, Youming;
        /// <summary>邪道法宝: 羽灯(5), 幻化两只鸟妖。</summary>
        public bool Yudeng;
        /// <summary>心灯庙神通: 镇心印(6)、狮子吼(7)、金刚定(8)。传灯手 = Palm + 功法 chuandeng。</summary>
        public bool Seal, Roar, Vajra;
        /// <summary>新法宝(Sim.NewFabao.cs): 血蝠(雾都)、判书/蝉蜕衣/匿众纱(风雨楼)、梯云纵/护体剑罡(青云)。门派默认配置暂不带, 背包里从「门派可用法宝」(Sects.PoolOf)装上。</summary>
        public bool Xuefu, Panshu, Tiyun, Jiangang, Chantui, Nizhong;
        /// <summary>这套配置来自哪个门派的默认配置(Sects.LoadoutOf 填写; 只给背包算「已有」用: Gear.Owned 会把该门派的可用法宝也算进去)。不影响带了什么。</summary>
        public string Pool;
    }

    public partial class Actor
    {
        /// <summary>门派 id: qingyun / xindeng / wudu / fengyu(空 = 按旧逻辑)。</summary>
        public string Sect = "";
        /// <summary>镇心印: 身法被禁剩余秒数(遁/乾坤梭/人剑合一/飘摇/血遁全部不可用)。</summary>
        public float MoveLockT;
        /// <summary>定身剩余秒数(金刚杵/狮子吼): 走不动(击退照常), 同时身法被禁(MoveLockT)。</summary>
        public float RootT;

        // ---- 风雨楼 · 飘摇 ----
        public float PiaoT, PiaoDur, PiaoCd;          // 进行中剩余时间 / 总时长 / 冷却
        public Vec3 PiaoP0, PiaoP1, PiaoP2, PiaoP3;   // Z 字轨迹的四个折点
        // ---- 风雨楼 · 幽冥刺 ----
        public int YoumingSt;                         // 0 无 / 1 蓄力中 / 2 悬浮待发
        public float YoumingT, YoumingCd;             // 蓄力或悬浮已用时间 / 冷却
        // ---- 羽灯 ----
        public bool YudengOn; public float YudengCd;
        public List<Actor> Phantoms = new List<Actor>();
        public Actor Summoner;                        // 非空 = 我是被幻化出来的鸟妖
        public bool Phantom => Summoner != null;
        // ---- 心灯庙 ----
        public float VajraT, VajraCd, RoarCd, SealCd, SealCastT;
        public Actor SealTarget;
        /// <summary>心灯被毁: 失去心灯录的全部加成(灵光寺关卡)。</summary>
        public bool LampBroken;
        // ---- 关卡 ----
        /// <summary>逃跑目标已跑掉(山道截杀)。</summary>
        public bool Escaped;
    }

    public partial class AiState
    {
        /// <summary>逃跑模式(山道截杀): 沿 FleeRoute 航点逃向终点, 被追近时回身缠斗 FleeBackT 秒。</summary>
        public bool Flee; public int FleeRoute; public int FleeWp; public float FleeBackT, FleeBackCd;
        /// <summary>灯师(心灯庙)AI 开关。</summary>
        public bool Monk;
        /// <summary>邪修会用羽灯的概率(每次判定)。</summary>
        public float YudengP = .5f;
    }
}
