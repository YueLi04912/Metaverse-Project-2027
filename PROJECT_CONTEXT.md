# Project Context: 画中一刻：虹桥疑案 (v1.1)

## 1. 核心定位与硬性边界
- 形态：Windows 10/11 64 位桌面端“普惠式元宇宙”文化互动应用（键鼠 + 指向性桌面麦克风）。
- 引擎：Unity 6.3 LTS (6000.3.31f1) + URP（必须兼容 Render Graph）。
- 美术参考：仅参考北宋·张择端本《清明上河图》（北京故宫博物院藏真迹，无柱木拱虹桥，暖黄旧绢淡设色）。
- 明确排除（严禁自行引入）：VR/MR/AR、WebGL、移动端、macOS 硬性兼容、3DGS、运行时实时 AI 生成 3D、运行时实时 AI 重绘原画、链上 NFT、强依赖公网上传的二维码功能。

## 2. 架构铁律
- 单场景预加载：2D 长卷 UI 与 3D 虹桥场景必须在同一个 Unity Scene 中，严禁使用 `SceneManager.LoadScene` 切场景。
- 7 状态机：`IdleScroll` -> `TransitionTo3D` -> `Explore3D` -> `Dialogue` -> `TransitionTo2DAndSwap` -> `Colophon` -> `Reset`。
- 状态隔离：处于 2D 时彻底禁用 3D 输入、物理/碰撞、NPC 脚本与近景空间音频；点击【入画】瞬间锁 UI 射线防重复触发。
- 三处险情模块化：船桅危悬（Boat）、桥顶争道（BridgeTop）、陡坡惊车（SlopeCart）必须由独立的 `ScriptableObject` 配置驱动，带 `isEnabled` 开关；关闭任意一项后仍须能完整跑通全流程。
- 改画机制：使用离线预置、像素级对齐原画底图的“平顺版”透明 PNG 图层 + 运行时水墨涟漪 Shader 零延迟淡入替换。

## 3. 展台模式与复位规范
- 双模式：`SingleCaseQuickPlay`（单案快玩：化解任一险情即可进入卷尾题跋）与 `FullScrollMode`（全卷通关：完成全部已启用险情）。
- 全量复位：提供 `F12` 快捷键 + 屏幕角落工作人员可见的【重置演示】小按钮；复位必须清空所有对话历史、情绪/化解分、改画图层 Alpha 与印章、NPC 动画状态、全部 AudioSource 播放、鼠标锁状态与长卷缩放偏移。
- 智能待机回卷：2 分钟无操作自动复位回 2D 展卷，但在 `Dialogue` 状态（玩家正在输入或等待回复）时必须暂停倒计时。

## 4. AI 对话与题跋计分契约
- 单主语言语音输入 + 常驻文字输入框 + 2–3 个快捷策略气泡兜底。
- 单轮 LLM JSON Schema 字段：`npc_reply`, `emotion_state`, `emotion_delta`, `score_etiquette`, `score_empathy`, `score_actionability`, `resolution_delta`, `animation_trigger`, `is_resolved`。
- C# 防刷分与防卡死：情绪初始 40/100，化解初始 0/100（满 100 成功；情绪归零或满 6 轮进入“暂未平息”分支并平滑退卷）；相邻轮次文本重复/高度相似时，C# 强制将该轮 `resolution_delta` 置 0。
- 分段超时快降（不做反复重试）：STT 3s（转文字/气泡）、LLM 5s（切本地 3 轮精编分支）、TTS 3s（降级纯字幕）。
- 确定性题跋定级：C# 汇总三维度得分（沟通策略 0–10、宋代礼俗 0–10、化解效率 0–10，总分 30）：≥24 神品、16–23 妙品、10–15 逸品、未化解或 <10 待察。LLM 仅做 80–120 字半文半白润色并强制引用玩家 1–2 句原话；成功与失败分支均生成题跋，支持本地导出长图。

## 5. 视觉与版权规范
- 轻绢本 3D 规范：材质 `Metallic = 0`、`Smoothness` 0.08–0.15；叠加 URP Global Volume 暖绢调色 + 兼容 Render Graph 的极细深棕灰描边 + 5%–10% 透明古绢 UI 叠底。
- 字体：必须使用免费可商用中文字体或安全回退，避免中文乱码。
