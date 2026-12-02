# 雪松平安夜球场模型

`lodge-and-sleigh.glb` 是项目原创资产，由 Blender 生成。含木屋、积雪瓦面、窗扇和双滑板雪橇，以米为单位，模型枢轴在地面，正面朝 glTF 的正 Z。项目使用 r187 GLTFLoader 在进入圣诞场时加载。

可编辑源为 [build-christmas-architecture.py](../../scripts/build-christmas-architecture.py)。在仓库根目录用 Blender 后台运行该脚本可重建模型。木纹与粒雪贴图由脚本生成并打入 GLB。

`sequoia-bark*.png` 和 `cedar-bark*.png` 是项目原创的树皮颜色图与高度图，由 [build-christmas-bark.py](../../scripts/build-christmas-bark.py) 在 Blender 中生成。树身、根部和伤疤几何由 [christmas-court.js](../../src/rendering/christmas-court.js) 在游戏中生成。巨杉的纤维、深沟和旧火疤参考[美国国家公园管理局](https://www.nps.gov/seki/learn/nature/bigtrees.htm)，雪松的灰褐色裂片参考[北卡州立大学的雪松资料](https://plants.ces.ncsu.edu/plants/cedrus-deodara/)。

雪松造型参考 [日本东北森林管理局的树皮实拍](https://www.rinya.maff.go.jp/tohoku/sidou/jumoku/shubetu/himarayasugi.html)和 [Hudson River Park 的树皮与枝基近照](https://hudsonriverpark.org/the-park/gardens-and-trees/trees-of-hudson-river-park/deodar-cedar/) 中灰白裂片的比例与开裂边缘。树形参考 [爱丁堡皇家植物园的整树照片](https://stories.rbge.org.uk/archives/25678)。可复查的开放照片还有 [David J. Stang 的树皮近照](https://commons.wikimedia.org/wiki/File:Cedrus_deodara_7zz.jpg)（CC BY-SA 4.0）和 [John Tann 的野外整树照片](https://commons.wikimedia.org/wiki/File:Cedrus_deodara,_Himalayan_cedar_(5890363586).jpg)（CC BY 2.0）。这些照片用于观察形态，游戏中的网格和贴图由项目生成。
