# 交接：战斗 BGM 与配音试验（2026-12-04）

## 1. 战斗 BGM（代码已在 git 里）
- 代码：`UnityProject/Assets/_Qingyun/Game/GameAudio.cs`。`FightFirst` 表按 `Sim.FightKind` 指定每场战斗第一首，之后随机，不会连放同一首；换场景（`GameApp.BuildScene` → `Audio.SetScene`）就从第一首重新开始。
  - cloudgroup → 赤黑诀别；evil_temple（邪道第二章·灵光寺）→ 天佛窟·迦摩战；evil_palace（邪道第三章）→ 塞外战场；puppet / zhaoling → 向阳而生；其余随机。
- 曲库：`UnityProject/Assets/_Qingyun/Resources/Audio/Bgm/`
  - `chihei_juebie.ogg`（已在 git）
  - `tianfoku_jiamo.mp3`、`saiwai_zhanchang.mp3`、`xiangyang_ersheng.mp3`：**不在 git 里**（按规矩不提交），要单独拷过去，连同 `.meta` 和 `Bgm.meta`。
  - 来源：B站 BV1qtgKz9EqR（迦摩战）、BV1XD421V7H8 P21（塞外战场）、BV1BN15zNEdN（向阳而生）。
- 响度：全部 EBU R128 两遍 loudnorm 到 −14 LUFS、true peak −1。新加曲子也要这么处理。meta 里设 `loadType: 2`（流式）、`normalize: 0`。
- 还没在 Unity 里实际跑过验证。可以用 AutoShot 的 audioinfo 命令看当前 BGM 名。

## 2. 原创天佛窟试听（没进游戏）
- `Music/tianfoku_original.py`，佛号音节在 `Music/chant_src/`，成品在 `Music/out/天佛窟_原创_试听.mp3`。用户已叫停自制音乐，只留着备查。

## 3. 配音：VoiceStudio
- 仓库 debpalash/VoiceStudio（AGPL-3.0）。安装包 v0.5.9-beta.12-win-x64，150.8 MB，SHA256 `2128270fcda179ad42bbecc045022bbbb6bdb66bff88d50b92b5eb731b7f3cd6`，没有代码签名。
- 授权：默认 OmniVoice 权重只能非商用（CC-BY-NC）；IndexTTS 2.5 用 bilibili 模型许可（月活 1 亿 / 营收 10 亿以下免费），正式配音选它；CosyVoice 3 作为显存不够时的备选。
- 本机状态：已装好，首次启动的设置还没做，所以后台接口（`http://127.0.0.1:3900/elevenlabs`）没起来。
- 下一步：打开 App 完成首次设置 → 装 IndexTTS 2.5 → 到 Design 页按 `Tools/voice_test/声线设计.md` 做 6 个角色声线，存档时名字里要有角色名 → 运行：
  ```
  python Tools/voice_test/try_voices.py --list
  python Tools/voice_test/try_voices.py
  ```
  输出在 `Tools/voice_test/out/`，新声线和游戏现有 edge-tts 版本并排对比。
- 现有台词音频：`StreamingAssets/Audio/<hash>.mp3`，hash 是对 "说话人|台词" 的 UTF-16 做 FNV-1a（和 `Voice.Hash` 一致）。正式替换时按同名覆盖就行。

## 4. AI 作曲工具（只是调研，没用）
MiniMax Music、Mureka、ElevenLabs Music、ACE-Step（本地开源）。商用前先看各家条款；不要用"模仿某首曲子"的提示词。

## 5. 在另一台电脑上接着做时给 Claude 的开场白
> 读 Docs/HANDOFF_音频与配音.md，接着做第 3 节的配音试听：完成 VoiceStudio 首次设置，装 IndexTTS 2.5，按声线设计.md 做 6 个声线，跑 try_voices.py 出对比音频。另外在 Unity 里验证第 1 节的 BGM 规则。
