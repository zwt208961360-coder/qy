# 角色模型放置目录 / Character models

> **现状(精致人物管线)**: 人物现在由 `Tools/Blender/chars` 的 Python 生成器出模
> (`python Tools/Blender/chars/build.py all`, 只需 numpy, 有 Blender 时可加 `--fbx`),
> 输出到 `Models/Characters/Resources/CharModels/<id>.bytes + <id>_tex.png`,
> 运行时由 `Game/CharModels.cs` + `Game/ActorView.CharModel.cs` 加载(蒙皮网格, 骨骼由原程序化枢轴驱动)。
> `CharModels.Enabled = false` 或删掉资源即回到下文的旧画法(LP.Humanoid / player.vrm)。

游戏目前是**全程序化建模**（`Assets/_Qingyun/Game/Lowpoly.cs` 里的 `LP.Humanoid` 用旋转体拼人），
没有导入过任何 fbx。要在脸部/手上做到"真人级"，最省事的是换成现成的绑定人形模型。

把下载好的模型（.fbx 或整个解压后的目录）放到这个文件夹里，告诉我一声，我来做后续集成：

1. 把 FBX 的骨骼映射到现有 `LP.Rig`（`Torso / Head / ArmL / ArmR / LegL / LegR`），
   这样 `Views.cs` 里现有的程序化动作（走跑摆臂、出招抬臂、举盾）可以继续用；
2. 用 `Mats.Toon` 重建材质，保留门派/变身换色的逻辑；
3. 保留程序化人形作为 NPC/远处群众的 fallback。

## 推荐（都是 CC0，可商用、免登录）

| 资源 | 链接 | 说明 |
| --- | --- | --- |
| Quaternius · Universal Base Characters | https://quaternius.com/packs/universalbasecharacters.html | 6 个男女基础人形，带 Humanoid 骨骼，FBX/glTF/Blend，风格和现在的低多边形最接近 |
| Quaternius · Universal Animation Library | https://quaternius.com/packs/universalanimationlibrary.html | 配套动画（走跑跳攻击），如果不想自己写动作可以直接用 |
| Kenney · Animated Characters | https://kenney.nl/assets/animated-characters | 更卡通、面数更低，带换色贴图，适合当备选 |

（Mixamo 也能用，但需要登录 Adobe 账号才能下载 FBX。）

> 注意：本会话的沙箱不能访问外网（`curl` 报 `schannel: AcquireCredentialsHandle failed: SEC_E_NO_CREDENTIALS`），
> 所以我没法自己下载，需要你点一下下载并放到这个目录。
