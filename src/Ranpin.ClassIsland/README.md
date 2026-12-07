# Ranpin 点名 · ClassIsland 插件

这个插件让 Ranpin 的「闪抽」结果通过 ClassIsland 的「标题」提醒（遮罩）显示。

## 安装

1. 关闭 ClassIsland。
2. 把整个 `ranpin.classisland` 文件夹复制到 ClassIsland 的插件目录：
   - 便携版：`<ClassIsland 目录>\data\Plugins\`
   - 安装版：`%LOCALAPPDATA%\ClassIsland\Plugins\`
3. 重新启动 ClassIsland。

## 使用

1. 打开 ClassIsland 的「提醒」设置，确认「Ranpin 点名」提醒渠道已启用。
2. 启动 Ranpin，右键/左键托盘图标 →「显示悬浮窗」。
3. 点击悬浮窗「闪抽 Pro」，ClassIsland 会以主题色标题提醒显示被抽中的姓名。
4. 连续点击时，上一条通知会立即取消，直接开始下一条，不会排队等待。

## 说明

- Ranpin 与 ClassIsland 通过本机文件邮箱 `%LOCALAPPDATA%\Ranpin\bridge` 通信，不经过网络。
- 如果 Ranpin 的「联动检测」显示未连接，请确认 ClassIsland 正在运行、插件已放入正确目录，并重启过 ClassIsland。
- 本插件只使用遮罩（标题）提醒，不显示正文进度条。
