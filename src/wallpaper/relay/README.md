# 湖畔回响 · Ripple

开场使用隔湖远景，桌面使用近岸视角。两者共用金球模型和 60 fps 时间轴。先按照上一层的 [使用说明](../使用说明.txt) 生成 `../snitch/frames/000.rgba` 至 `119.rgba`。在本目录执行

```powershell
python letter.py render
python continuous.py
python overture.py
```

* `Ripple.mp4` 是 16 秒的单次循环。配套的 `Ripple.jpg` 是它的第一帧。额外的 `Ripple.play.mp4` 复用同一组视频帧，供 Windows 播放器使用。
* `Lumos.mp4` 是 4 秒的开场。前半段采用独立的近景轨迹，再平滑接入壁纸的轨迹。第 240 帧只用于校验金球的位置和倾角，不写入短片。壁纸从下一帧接手。
* `handoff.json` 记录循环边界前两秒至后一秒的归一化位置、半径、倾角和翅膀相位。原点为画面左上角。
* 修改开场以后，需要用 FFmpeg 的 `fps=24,scale=1440:900:flags=lanczos` 和 `-q:v 3` 输出 96 个 JPEG。按时间顺序先写入 96 个小端 32 位帧长度，再顺序追加所有 JPEG 的字节，得到 `../../lumos/player/SafetyReel.bin`，然后重新编译登录播放器。

脚本依赖 Python、NumPy、OpenCV、ModernGL、imageio-ffmpeg 和支持 OpenGL 3.3 的显卡。最终画面分辨率为 2560 × 1600，建议为两倍宽高的中间渲染目标预留显存。
