# aiBA HTML 入口清单

基于 `32a2121` 的 Git 跟踪文件。新增或移除页面时同步改表。维护归口按职责登记，具体执行者写在对应 PR。

| 路径 | 类型 | 维护归口及已知用途 |
| --- | --- | --- |
| `index.html` | production | 技术负责人。正式游戏首页、预览和部署冒烟。 |
| `character-lab.html` | tool | 角色负责人。角色模型、姿势和截图，`scripts/character-lab.shots.mjs` 使用。 |
| `viewer.html` | tool | 角色与装备负责人。装备外观、独立模型、截图和模型回归脚本使用。 |
| `viewer/3d-compare/index.html` | tool | 角色负责人。3D 角色对比，清理前核实分享路径。 |
| `experiments/castle-hoop-craft/index.html` | experiment | 场景负责人。城堡篮架 Sand3D 和 Blender 样件，同场同机位切换及静音试投。 |
| `experiments/facet/index.html` | experiment | 角色负责人。Facet 角色实验。 |
| `experiments/facet/roster.html` | experiment | 角色负责人。Facet 球员阵容实验。 |
| `experiments/kobe/index.html` | experiment | 角色负责人。科比模型实验。 |
| `experiments/tennis-pano/index.html` | experiment | 体感负责人。网球体感与云台实验。 |
| `experiments/tripo-star/compare.html` | experiment | 角色负责人。Tripo 球员对比。 |
| `experiments/tripo-star/curry-pose-match.html` | experiment | 角色负责人。库里姿势对照。 |
| `experiments/tripo-star/curry-pose-stage.html` | experiment | 角色负责人。库里姿势检查。 |
| `experiments/tripo-star/game-tuner.html` | experiment | 角色负责人。模型及动作调整。 |
| `experiments/tripo-star/preview.html` | experiment | 角色负责人。角色预览。 |
| `experiments/tripo-star/real-game-shot.html` | experiment | 角色负责人。角色投篮实验。 |
| `block-3pt-kingv2.47.1-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.2-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.5-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.6-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.7-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.8-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.9-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.10-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.14-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.15-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.16-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.17-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.18-modular.html` | legacy | 技术负责人。旧版本路径，待引用核对。 |
| `block-3pt-kingv2.47.19-modular.html` | legacy | 技术负责人。盘点时曾与 `index.html` 一致。已从发布生成流程解耦，待引用核对。 |
| `block-3pt-kingv2.48.0-modular.html` | legacy | 技术负责人。r187 切换时的版本快照，保留历史路径。 |

旧架构文档中的 `/next/` 描述的是历史迁移入口。盘点主线没有这个目录或路由，实验盘点时不要把它当成当前入口。

## 清理 PR 的验收

1. 查代码、脚本、文档和可访问的线上分享引用，记录两个托管地址各自的路径与子目录规则。共享脚本引用的旧 HTML 只代表历史入口文件，整版回查以提交树为准。
2. 保留仍有调用方的路径或做兼容跳转。先从预览确认游戏首页、主要模式和已有工具正常，再验证受影响的旧链接和分享参数。
3. 归档候选逐项更新本表。新版本用 Git tag 或已核实的发布记录标记，停止复制整份游戏入口。
