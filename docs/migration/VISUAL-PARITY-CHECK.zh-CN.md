# Unity 与网页画面对照验收

本流程由 **agy 负责截图与场景证据**，**Codex 负责配对校验工具和验收报告**。工作路径互不覆盖：Unity 场景、Prefab、角色与捕获入口由 agy 写入 `UnityProject/Assets/AiBA/Presentation/`；对照工具位于 `scripts/visual-parity-diff.py`。

## 配对要求

网页与 Unity 必须使用同一冻结网页 SHA、同一用例、模式、场地、人物和人物坐标、动作阶段与时间、相机位置/旋转/FOV、场景时间、天气、光照、UI 显隐、画质档及分辨率。每张 PNG 提供同名 JSON sidecar；工具会逐字段拒绝不匹配或缺少元数据的图像。

示例 sidecar：

```json
{
  "case_id": "VEN-07-FREEPRACTICE-ARC",
  "web_source_sha": "71d350909d13859c5ad2626d4e6cedce5ad33c3c",
  "mode_id": "freePractice",
  "venue_id": "shonanCoast",
  "player_id": "star30",
  "player_position_m": [0.0, 0.0, 0.0],
  "pose_id": "ready",
  "pose_time_ms": 0,
  "camera_position_m": [0.0, 3.05, 3.25],
  "camera_rotation_deg": [0.0, 0.0, 0.0],
  "camera_fov_deg": 54.0,
  "scene_time_ms": 0,
  "ui_state": {"hud": false, "tutorial": false, "menu": false},
  "weather_state": "clear",
  "lighting_state": "venue-default",
  "quality_preset": "parity-1280x720",
  "resolution": [1280, 720]
}
```

两边必须使用相同字段和值。Unity 和网页坐标若不同，捕获前先通过场景坐标映射换算到同一约定，不要删掉元数据字段来绕过检查。

## 运行

```bash
python3 scripts/visual-parity-diff.py \
  --reference artifacts/web-vs-unity/web_shonancoast_arc.png \
  --candidate artifacts/web-vs-unity/unity_shonancoast_arc.png \
  --reference-meta artifacts/web-vs-unity/web_shonancoast_arc.json \
  --candidate-meta artifacts/web-vs-unity/unity_shonancoast_arc.json \
  --out-dir /tmp/aiba-parity/ven-07-arc
```

`report.json` 会记录两张图的 SHA-256、尺寸、RGB 平均绝对误差、RMSE、阈值以上像素比例及每通道差异；`overlay.png` 用于观察轮廓错位，`difference.png` 用于定位差异集中区域。工具不设“视觉通过”阈值，也不代替人工审片、动作连续帧检查或 iPhone 实机验收。`NOT_COMPARABLE` 表示截图条件不匹配，必须重新捕获；可比较的图仍须由评审人给出通过/不通过及原因。

当前 Web 与 Unity 的历史截图没有完整配对 sidecar，且镜头/人物/UI 状态不同，不能回填猜测的元数据。应按同一用例重新捕获后再用本流程验收。
