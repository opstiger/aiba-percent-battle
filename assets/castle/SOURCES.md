# 移动城堡素材

## 篮架铁件

- `forged-hoop-fittings.glb` 是项目原创的铸铁底鞋、钢板抱箍、法兰及折弯管，由 Sand3D 1.7.0 和 Blender 5.2 生成。模型以米为单位，原点在甲板面，正 Z 朝向篮板。[重建和对比说明](../../experiments/castle-hoop-craft/README.md)

## BGM

- `where-the-wind-finds-home.mp3`（当前赛场主题，`castleBgm`）：用户提供的《Where the Wind Finds Home》原曲（156.8s / 44.1kHz 立体声）。入库前统一做了 -5.2dB 线性增益（-10.8 → -16.4 LUFS 综合响度，真峰值 +0.5 → -4.7 dBFS，顺便消掉原盘的削波），再以 160kbps MP3 重编码，体积 3.0MB。运行时的元素音量 `EXT_DEFAULT_VOLUME.castleBgm` 为 0.80，经 `musicBus`(0.72)×`master`(0.95) 后约 -21.6 LUFS，比主菜单 BGM 低 3~4 dB；**进比赛不停播**，只压到 `CASTLE_BGM_GAME_VOL`(0.60)≈-24 LUFS 当场景底乐，离开城堡场景才淡出。
- `castle-anime-theme.mp3`: 由 ElevenLabs Music v2.5 (`music_v2_5`) 创作的日系吉卜力奇幻圆舞曲（手风琴、钢琴、木管与温暖提琴管弦乐交织）。**已被上面那首替换，当前代码不再引用**，留在库里作为替换前的备份。

## 场景音效（均为 12s 无缝循环）

- `castle-walk-loop.mp3`: 巨型蒸汽朋克机械腿行走、铁关节与齿轮咬合节奏步伐（ElevenLabs SFX v3）。
- `castle-steam-loop.mp3`: 蒸汽机锅炉排气。**2026-11-30 重做**：原素材是铺满 0–15kHz 的连续白噪声（频谱上没有任何间隙，峰值能量在 2–8kHz），实际听感就是"高频、从头响到尾"。现在用同一素材过了 24dB/oct 低通（截止 1.1kHz）+ 55Hz 高通，再按 4s 周期做 3 次排气包络（升 0.14s / 衰减 1.05s，其余时间静音），峰值归一到 -16dBFS；混音电平同时从 .35 降到 .18，实测循环 -31.8 LUFS，混音里约 -47 LUFS 均值、-32 dBFS 峰值。处理过程用 `scripts/process-castle-steam.py` 固化（参数：低通 1.1kHz、55Hz 高通、12s/3 次排气、升 0.14s / 衰减 1.05s）。
- `castle-wind-loop.mp3`: 高海拔山巅城堡呼啸风声。
- `castle-pasture-loop.mp3`: 高山草甸微风铜铃、鸣禽与花丛夏虫悠扬环境声。
