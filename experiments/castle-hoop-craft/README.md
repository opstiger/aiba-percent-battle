# 哈尔城堡篮架建模试样

用本地静态服务器打开本目录的 `index.html`。在侧后和抱箍特写中切换「原版」与「Blender 样件」。点「静音试投」进入正式游戏的三球练习，按住空格蓄力、松开出手。可加 `?quality=low` 查看低画质。此页和正式球场共用 `assets/castle/forged-hoop-fittings.glb`。

重做铸铁底鞋、钢板抱箍、法兰和折弯管。原场地木梁、篮板、篮圈和碰撞位置用于对照。原点在底鞋中心的甲板面，GLB 以米为单位，正 Z 朝向篮板，正 Y 向上。新旧版共享球场灯光、天气和相机。形态参考[科学博物馆集团的老式蒸汽管件图纸](https://collection.sciencemuseumgroup.org.uk/documents/aa110074450)。GLB 为项目原创模型。

## 重建

试样用 Sand3D 1.7.0 建零件，Blender 5.2 做倒角、顶点色磨损、材质合批与 GLB 导出。本机 Blender 自带 `bpy`，Sand3D 用 `--no-deps` 安装在独立目录。

```bash
uv pip install --no-deps --target /tmp/aiba-sand3d-1.7.0 'sand3d==1.7.0'
PYTHONPATH=/tmp/aiba-sand3d-1.7.0 /Applications/Blender.app/Contents/MacOS/Blender \
  --background --factory-startup --python-use-system-env --python-exit-code 1 \
  --python experiments/castle-hoop-craft/build.py
```
