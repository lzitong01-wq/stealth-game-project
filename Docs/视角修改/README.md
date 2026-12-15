# 视角修改 · 正交镜头缩放

**给定一个倍率，镜头从当前画面平滑变到目标大小。** 取消请求后，镜头回到该场景自己的默认尺寸。玩家位置、房间、交互物和剧情条件都由调用方处理。

这是独立的设计包，包含本说明和带交互示意的 [HTML 版](视角修改.html)。可将整个文件夹单独复制。以下类和接口均为拟新增设计，尚未改动游戏工程。

## 01　调整视角大小

| 操作 | 输入倍率 | 基础尺寸 12 | 基础尺寸 4.5 |
|---|---:|---:|---:|
| 推近 | 0.80 | 9.6 | 3.6 |
| 恢复 | 无请求 | 12 | 4.5 |
| 拉远 | 1.15 | 13.8 | 5.175 |

正交尺寸越小，角色看起来越大。画面宽度按 `2 × 正交尺寸 × 宽高比` 计算，单位为相机画面水平方向的世界单位。斜俯视下，地面纵深还受俯角影响。尺寸乘 0.8，角色在屏幕上的高度变为原来的 1.25 倍。

<!-- PREVIEW -->

## 02　独立文件夹怎么放

建议实现时把通用部分放在 `Assets/Scripts/Stealth/CameraZoom/`。保留原有跟随相机的路径、脚本引用和序列化字段。关卡脚本放在该目录外。这样，换一个关卡或接入剧情镜头时可以复用同一套缩放计算。

| 拟新增文件 | 负责的工作 | 依赖 |
|---|---|---|
| `CameraZoomState.cs` | 保存当前显示尺寸和初始化状态，计算下一帧的尺寸。每台相机各持有一份。 | 只接收数值和重置标记，可脱离场景测试。 |
| `CameraZoomSource.cs` | 定义供 Inspector 引用的抽象组件，约定如何获取倍率和清空来源状态。 | Unity 的 `MonoBehaviour` 与 `Vector3`。具体来源在文件夹外实现。 |

**依赖方向**　跟随相机使用上面两个类型。关卡端的具体组件继承 `CameraZoomSource`。通用文件夹无需引用玩家控制器、具体区域、关卡会话或场景资源。

## 03　调用方传什么

`CameraZoomSource` 提供 `TryGetMultiplier(Vector3 position, out float multiplier)` 和 `ResetSource()`。返回 true 表示有有效目标，false 表示恢复默认。来源可以忽略位置，直接按剧情状态给值。多个来源需要同时生效时，由调用方先选定一个结果。

`CameraZoomState.Step(baseSize, multiplier, deltaTime, t95, snap)` 只返回本帧尺寸。只有跟随相机在正常逐帧更新中将结果写入 `Camera.orthographicSize`。建议接入顺序如下。

~~~text
准备重新定位时，先清空来源历史，再查询本帧倍率
有有效请求 → 使用请求倍率，t95 = 0.45 秒
没有请求   → 倍率 = 1，t95 = 0.60 秒
显示尺寸 = Step(配置基础尺寸, 倍率, Time.deltaTime, t95, 是否重新定位)
将显示尺寸写给当前正交相机
~~~

倍率须为有限正数，建议试调范围 0.7～1.3。来源缺失、禁用或返回无效值时按无请求处理。基础尺寸无效时保留上次有效值并提示配置错误，首帧可用相机现有的有效尺寸兜底。不要把逐帧输出作为下一帧的基础值。

## 04　平滑过渡与重置

`t95` 表示完成 95% 变化所需的游戏时间。切换目标时沿用当前显示尺寸。推近到一半就拉远，画面会从中间值直接转向新的目标。

~~~text
目标尺寸 = baseSize × multiplier
首次计算或 snap → 当前尺寸 = 目标尺寸
否则，若 deltaTime > 0 →
    权重 = 1 - exp(-ln(20) × deltaTime / t95)
    当前尺寸 += (目标尺寸 - 当前尺寸) × 权重
    若与目标相差不足 0.001，则精确收尾
返回当前尺寸
~~~

- 进入、换目标与恢复时间在跟随相机的 Inspector 配置，进入和换目标共用一个参数。时间须为有限正数，无效时回退到对应建议值。
- 暂停时冻结普通过渡，QTE 慢动作与跟随同步。首次定位和重开优先于暂停。
- 首帧、更换玩家、重新启用、切换来源或 `Snap()` 后，先重置来源，再按当前请求直接定位。普通进出区域保持同一来源组件，只更新请求。移除或禁用来源时清空其历史，平滑恢复基础值。
- 跟随目标丢失时清理历史，下次有效时重新定位。透视相机跳过尺寸计算，保留原位置跟随，切回正交时重新初始化。

## 05　接入现有项目

在 `StealthFollowCamera.LateUpdate()` 原来直接写入正交尺寸的位置接入上述计算，放在首次定位提前返回之前。保留原有位置跟随、旋转和 `followSharpness`。进出区域时无需调用 `Snap()`。保留 `orthographicSize` 字段给场景和构建脚本使用。

| 核查项 | 对实施的影响 |
|---|---|
| 本地及远端 `QingDeng · 41d63a4` | `Level1Team` 的跟随尺寸为 12，俯角 32°、偏航 45°、距离 31。办公室测试场景尺寸为 4.5。无区域时须各自保持原值。 |
| GitHub `main · 01e09ff` | `OfficeSession` 可在绑定时应用 `StealthCameraSceneSettings`，有 Profile 时优先用 Profile。使用应用后的基础值。区域切换时不要调用 `ApplySettings`，它会直接写尺寸并重置定位状态。保留两条定位路径里的 `RefreshOcclusionFade()`。 |
| 场景重开与构建 | `ResetLevel` 先重置玩家再绑定相机。让 `Snap()` 同时重置缩放历史。编辑器的 `DemoBuild` 也会读取基础值，保留字段名与语义，避免丢失已保存的配置。 |
| 移动和可见范围 | 玩家使用相机的 right / forward 计算移动方向。保持角度和距离，缩放只改正交尺寸。敌人感知参数、道具射程与交互距离保持原值。 |

## 06　脱离关卡怎么验收

直接传入数值即可检查，无需创建触发器或加载关卡。

| 操作 | 预期结果 |
|---|---|
| 基础 12，先以倍率 1 初始化，再切至 0.8 | 0.45 秒后约为 9.72，最终为 9.6。 |
| 从稳定的 9.6 取消请求 | 0.60 秒后约为 11.88，最终为 12。 |
| 推近中途传入 1.15，再令时间增量为零 | 从当前值转向 13.8，暂停时保持当帧数值。 |
| 以基础 4.5 和倍率 0.8 重置 | 同帧输出 3.6，取消请求后回到 4.5。 |
| 两台相机分别传入不同倍率 | 独立状态互不覆盖，基础尺寸始终不变。 |

**验收状态**　已对照两条分支的源码与场景数据，并按公式在 30、60、120 FPS 下做了独立数值模拟。以推近到 9.6 为例，首次达到 95% 的时间分别为 0.467、0.450、0.450 秒，均在一帧误差内。这些结果仅验证公式，组件接入、场景重置和实际画面仍待 Unity 验收。

### 源码定位

- QingDeng　[逐帧写入与 Snap](https://github.com/lzitong01-wq/stealth-game-project/blob/41d63a44b87e77d5633f6343589d3dcef79cc231/Assets/Scripts/Stealth/StealthFollowCamera.cs#L29-L56) · [玩家绑定](https://github.com/lzitong01-wq/stealth-game-project/blob/41d63a44b87e77d5633f6343589d3dcef79cc231/Assets/Scripts/Stealth/OfficeSession.cs#L77-L92) · [第一关相机参数](https://github.com/lzitong01-wq/stealth-game-project/blob/41d63a44b87e77d5633f6343589d3dcef79cc231/Assets/Scenes/Level1Team.unity#L3358-L3441)
- main　[相机绑定与场景配置](https://github.com/lzitong01-wq/stealth-game-project/blob/01e09ffbc40489f5d793f4f66aaa7db1d37647af/Assets/Scripts/Stealth/OfficeSession.cs#L89-L116) · [配置优先级](https://github.com/lzitong01-wq/stealth-game-project/blob/01e09ffbc40489f5d793f4f66aaa7db1d37647af/Assets/Scripts/Stealth/StealthCameraSceneSettings.cs#L30-L49) · [跟随与遮挡刷新](https://github.com/lzitong01-wq/stealth-game-project/blob/01e09ffbc40489f5d793f4f66aaa7db1d37647af/Assets/Scripts/Stealth/StealthFollowCamera.cs#L45-L119)
