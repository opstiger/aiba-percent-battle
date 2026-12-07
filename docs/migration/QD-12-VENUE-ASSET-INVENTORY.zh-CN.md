# QD-12 · 首发场馆包体资产清点（29 版采样入口）

- **任务**：QD-12 · 场馆包体清点（只读），给 `AGY-S4` 移动端预算采样提供逐场入口。
- **基准**：`g5-full-migration` 工作树 `19e1bc83`（场馆资产自 `a9d8edf1` 起未变）；对应 `CDX` 的 1.0.19 / build 29 正式场馆布局。
- **扫描范围**：`UnityProject/Assets/AiBA/Resources/AiBA/Venues/<venue>/` 全部非 `.meta` 文件（7 场）。
- **口径**：磁盘字节 ÷ 1048576 = MiB；`.asset` 已逐一核对 YAML 头，全部为 `!u!43 Mesh`（0 例外）；`.png` 记为纹理、`.mat` 材质、`.prefab` 预制体。
- **交叉校验**：逐场合计与 `AGY-S4-MOBILE-BUDGET-REPORT.zh-CN.md` 的「磁盘体积 (MiB)」列**逐场完全一致**（见下表末列），可确认两侧是同一套 29 版资源。
- **性质**：只读清点，未改产品代码、未做包体压缩或真机实测。

## 一、逐场体积总览

| 场馆 | 文件数 | 合计 (MiB) | Mesh (MiB / 占比) | 纹理 (MiB) | 材质 (MiB) | 预制体 (MiB) | AGY-S4 磁盘 (MiB) |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `indoor` | 1300 | 492.5 | 484.7 / 98.4% | 5.2 | 0.6 | 2.1 | 492.5 |
| `theater90s` | 1171 | 490.6 | 483.1 / 98.5% | 5.2 | 0.5 | 1.8 | 490.6 |
| `walkingCastle` | 823 | 290.0 | 278.0 / 95.9% | 10.2 | 0.4 | 1.4 | 290.0 |
| `christmasEve` | 591 | 228.2 | 222.7 / 97.6% | 4.3 | 0.2 | 1.0 | 228.2 |
| `rainforest` | 357 | 203.5 | 186.8 / 91.8% | 16.0 | 0.1 | 0.6 | 203.5 |
| `flowerCourt` | 561 | 112.7 | 103.4 / 91.7% | 8.1 | 0.1 | 1.1 | 112.7 |
| `lunarCrater` | 460 | 19.8 | 12.9 / 65.2% | 5.9 | 0.2 | 0.9 | 19.8 |
| **合计** | 5263 | **1837.3** | **1771.7** | 54.7 | 2.1 | 8.8 | 1837.3 |

结论先行：**7 场 1,837.3 MiB 里 95% 以上是 A+ 管线烘焙出来的实例 Mesh**（逐对象一个 `mesh_*.asset`），纹理和材质合计不足 60 MiB。任何体积优化都应先打 Mesh（合并批次、顶点压缩/量化、LOD、重复资源去重），压缩纹理收益很小。

## 二、逐场 Top 10 最大资产

### `indoor`（合计 492.5 MiB，Top10 占比 39.9%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 50.73 | 10.3% | `Meshes/mesh_524.asset` |
| 2 | mesh | 35.07 | 7.1% | `Meshes/mesh_4.asset` |
| 3 | mesh | 15.07 | 3.1% | `Meshes/mesh_265.asset` |
| 4 | mesh | 14.30 | 2.9% | `Meshes/mesh_262.asset` |
| 5 | mesh | 14.15 | 2.9% | `Meshes/mesh_268.asset` |
| 6 | mesh | 14.10 | 2.9% | `Meshes/mesh_271.asset` |
| 7 | mesh | 13.92 | 2.8% | `Meshes/mesh_259.asset` |
| 8 | mesh | 13.49 | 2.7% | `Meshes/mesh_256.asset` |
| 9 | mesh | 13.29 | 2.7% | `Meshes/mesh_283.asset` |
| 10 | mesh | 12.60 | 2.6% | `Meshes/mesh_286.asset` |

### `theater90s`（合计 490.6 MiB，Top10 占比 40.1%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 50.73 | 10.3% | `Meshes/mesh_535.asset` |
| 2 | mesh | 35.07 | 7.1% | `Meshes/mesh_4.asset` |
| 3 | mesh | 14.87 | 3.0% | `Meshes/mesh_262.asset` |
| 4 | mesh | 14.41 | 2.9% | `Meshes/mesh_265.asset` |
| 5 | mesh | 14.27 | 2.9% | `Meshes/mesh_259.asset` |
| 6 | mesh | 14.18 | 2.9% | `Meshes/mesh_271.asset` |
| 7 | mesh | 13.67 | 2.8% | `Meshes/mesh_268.asset` |
| 8 | mesh | 13.64 | 2.8% | `Meshes/mesh_256.asset` |
| 9 | mesh | 13.06 | 2.7% | `Meshes/mesh_274.asset` |
| 10 | mesh | 12.78 | 2.6% | `Meshes/mesh_280.asset` |

### `walkingCastle`（合计 290.0 MiB，Top10 占比 61.9%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 26.93 | 9.3% | `Meshes/mesh_28.asset` |
| 2 | mesh | 26.93 | 9.3% | `Meshes/mesh_1.asset` |
| 3 | mesh | 26.93 | 9.3% | `Meshes/mesh_55.asset` |
| 4 | mesh | 25.38 | 8.8% | `Meshes/mesh_2.asset` |
| 5 | mesh | 25.38 | 8.8% | `Meshes/mesh_29.asset` |
| 6 | mesh | 25.38 | 8.8% | `Meshes/mesh_56.asset` |
| 7 | mesh | 9.14 | 3.2% | `Meshes/mesh_282.asset` |
| 8 | mesh | 7.34 | 2.5% | `Meshes/mesh_307.asset` |
| 9 | mesh | 3.05 | 1.1% | `Meshes/mesh_308.asset` |
| 10 | texture | 2.99 | 1.0% | `Textures/tex_4.png` |

### `christmasEve`（合计 228.2 MiB，Top10 占比 70.8%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 25.42 | 11.1% | `Meshes/mesh_3.asset` |
| 2 | mesh | 25.42 | 11.1% | `Meshes/mesh_2.asset` |
| 3 | mesh | 20.90 | 9.2% | `Meshes/mesh_35.asset` |
| 4 | mesh | 19.81 | 8.7% | `Meshes/mesh_8.asset` |
| 5 | mesh | 19.81 | 8.7% | `Meshes/mesh_9.asset` |
| 6 | mesh | 13.47 | 5.9% | `Meshes/mesh_5.asset` |
| 7 | mesh | 13.47 | 5.9% | `Meshes/mesh_6.asset` |
| 8 | mesh | 9.64 | 4.2% | `Meshes/mesh_12.asset` |
| 9 | mesh | 9.64 | 4.2% | `Meshes/mesh_11.asset` |
| 10 | mesh | 4.02 | 1.8% | `Meshes/mesh_17.asset` |

### `rainforest`（合计 203.5 MiB，Top10 占比 67.4%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 31.96 | 15.7% | `Meshes/mesh_50.asset` |
| 2 | mesh | 29.45 | 14.5% | `Meshes/mesh_4.asset` |
| 3 | mesh | 17.50 | 8.6% | `Meshes/mesh_41.asset` |
| 4 | mesh | 16.09 | 7.9% | `Meshes/mesh_42.asset` |
| 5 | mesh | 11.74 | 5.8% | `Meshes/mesh_40.asset` |
| 6 | mesh | 8.82 | 4.3% | `Meshes/mesh_56.asset` |
| 7 | mesh | 5.87 | 2.9% | `Meshes/mesh_58.asset` |
| 8 | mesh | 5.81 | 2.9% | `Meshes/mesh_43.asset` |
| 9 | mesh | 5.20 | 2.6% | `Meshes/mesh_51.asset` |
| 10 | mesh | 4.74 | 2.3% | `Meshes/mesh_59.asset` |

### `flowerCourt`（合计 112.7 MiB，Top10 占比 74.9%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 34.24 | 30.4% | `Meshes/mesh_12.asset` |
| 2 | mesh | 17.11 | 15.2% | `Meshes/mesh_13.asset` |
| 3 | mesh | 9.11 | 8.1% | `Meshes/mesh_10.asset` |
| 4 | mesh | 5.84 | 5.2% | `Meshes/mesh_9.asset` |
| 5 | mesh | 3.79 | 3.4% | `Meshes/mesh_177.asset` |
| 6 | mesh | 3.75 | 3.3% | `Meshes/mesh_14.asset` |
| 7 | mesh | 2.96 | 2.6% | `Meshes/mesh_2.asset` |
| 8 | mesh | 2.92 | 2.6% | `Meshes/mesh_494.asset` |
| 9 | mesh | 2.48 | 2.2% | `Meshes/mesh_16.asset` |
| 10 | texture | 2.25 | 2.0% | `Textures/tex_17.png` |

### `lunarCrater`（合计 19.8 MiB，Top10 占比 56.1%）

| # | 类型 | 体积 (MiB) | 占本场 | 文件 |
| ---: | --- | ---: | ---: | --- |
| 1 | mesh | 2.73 | 13.8% | `Meshes/mesh_2.asset` |
| 2 | texture | 1.17 | 5.9% | `Textures/tex_5.png` |
| 3 | mesh | 1.15 | 5.8% | `Meshes/mesh_14.asset` |
| 4 | mesh | 1.08 | 5.4% | `Meshes/mesh_1.asset` |
| 5 | texture | 1.05 | 5.3% | `Textures/tex_2.png` |
| 6 | texture | 0.98 | 4.9% | `Textures/tex_15.png` |
| 7 | prefab | 0.88 | 4.4% | `lunarCrater_APlus.prefab` |
| 8 | texture | 0.86 | 4.3% | `Textures/tex_3.png` |
| 9 | texture | 0.76 | 3.8% | `Textures/tex_1.png` |
| 10 | texture | 0.47 | 2.4% | `Textures/tex_16.png` |

## 三、跨场馆字节级重复（免费去重空间）

对 ≥1 MiB 的资产做 MD5 比对，存在下列完全相同文件，共可省 **51.1 MiB**：

| 体积 (MiB) | 份数 | 浪费 (MiB) | 文件 |
| ---: | ---: | ---: | --- |
| 35.07 | 2 | 35.07 | `indoor/Meshes/mesh_4.asset` = `theater90s/Meshes/mesh_4.asset` |
| 4.89 | 2 | 4.89 | `indoor/Meshes/mesh_162.asset` = `theater90s/Meshes/mesh_162.asset` |
| 2.43 | 2 | 2.43 | `indoor/Meshes/mesh_301.asset` = `theater90s/Meshes/mesh_301.asset` |
| 2.25 | 2 | 2.25 | `rainforest/Textures/tex_22.png` = `flowerCourt/Textures/tex_17.png` |
| 1.52 | 2 | 1.52 | `walkingCastle/Textures/tex_0.png` = `flowerCourt/Textures/tex_0.png` |
| 1.26 | 4 | 3.78 | `rainforest/Textures/tex_4.png` = `tex_5` = `tex_9` = `tex_10` |
| 1.18 | 2 | 1.18 | `indoor/Textures/tex_57.png` = `theater90s/Textures/tex_64.png` |

`indoor` 与 `theater90s` 共用同一套场馆壳体网格（同尺寸不同内容的 `mesh_524`/`mesh_535` 也已确认不是同一文件），去重时先核对这两场的引用，再合并到共享目录。

## 四、给 AGY-S4 的采样入口

按体积优先级取样本（每场取 1–2 个最大 Mesh + 1 张最大纹理即可覆盖 95% 成本形态）：

| 场馆 | 建议首个采样 Mesh (MiB) | 首个采样纹理 (MiB) |
| --- | --- | --- |
| `indoor` | `Meshes/mesh_524.asset` (50.73) | `Textures/tex_56.png` (1.24) |
| `theater90s` | `Meshes/mesh_535.asset` (50.73) | `Textures/tex_63.png` (1.23) |
| `walkingCastle` | `Meshes/mesh_28.asset` (26.93) | `Textures/tex_4.png` (2.99) |
| `christmasEve` | `Meshes/mesh_3.asset` (25.42) | `Textures/tex_2.png` (0.70) |
| `rainforest` | `Meshes/mesh_50.asset` (31.96) | `Textures/tex_22.png` (2.25) |
| `flowerCourt` | `Meshes/mesh_12.asset` (34.24) | `Textures/tex_17.png` (2.25) |
| `lunarCrater` | `Meshes/mesh_2.asset` (2.73) | `Textures/tex_5.png` (1.17) |

## 五、方法与复跑

```bash
cd UnityProject/Assets/AiBA/Resources/AiBA/Venues
# 逐场体积与分类统计 + Top10（Python 标准库，不含 .meta）
python3 - <<'PY'
import os
root='.'
for v in sorted(d for d in os.listdir(root) if os.path.isdir(d)):
    fs=[(os.path.join(dp,n),os.path.getsize(os.path.join(dp,n))) for dp,_,ns in os.walk(v) for n in ns if not n.endswith('.meta')]
    fs.sort(key=lambda x:-x[1])
    print(v, round(sum(s for _,s in fs)/1048576,1), 'MiB')
    [print('  ',round(s/1048576,2),p) for p,s in fs[:10]]
PY
```

## 六、未核实 / 边界

- 这是**工作树磁盘字节**，不是 iOS 构建包内实际占用：Unity Resources 打包会合并/剥离部分资产，未做 `xcodebuild` 产物解包对照。
- 未统计场景/Prefabs 目录下被隐藏的旧场地壳（`IndoorArenaAtmosphere` 运行时关闭的重叠底壳），如需剔除请让 AGY-S4 指定场景清单。
- 未测量压缩后（LZ4/LZMA、ASTC）收益，也未评估 Mesh 顶点量化在画质 Gate 下的可用率。
- 纹理数量少但 `.png` 在包内可能被转为 ASTC，体积排序以 `.png` 源文件为准。
