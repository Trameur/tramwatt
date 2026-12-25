# Tramwatt

Battery saver for gaming laptops. It keeps the NVIDIA GPU asleep when you are unplugged.

![panel on battery](docs/battery.png)

I have a big gaming laptop and I wanted to use it on my lap. Doing nothing, it was eating 27 to 62 W because one small app kept waking the RTX. With the GPU really asleep it sits around 11 W.

Tramwatt lives in the tray. The number is your battery. Click it to open the panel.

## What it does

- Shows if the NVIDIA GPU is awake, and which app woke it
- On battery, sends these apps to the integrated GPU. Plug the charger and they get their old setting back
- Switches the laptop screen rate when you plug or unplug
- Brightness, Windows power mode and CPU turbo, for battery and for AC
- Real power draw, time left, and the last hour as a chart
- On AC, CPU and GPU power and GPU temperature
- Real CPU speed, average of all cores with turbo. On my laptop Task Manager stays at 2.30 GHz even when turbo works
- CPU temperature on Intel laptops that share it. Click SHOW once, Windows asks for admin rights
- HP power modes on the HP OMEN MAX 16 (board 8D41). Performance on AC gives the GPU its full power, 172 W and not 95 W in my test. A custom mode sets the processor power, from 35 to 160 W (160 W is what OMEN Gaming Hub gives in Performance), and the speed you want in GHz. The fan cap works in all the modes on AC: you pick the loudest fan speed you want to hear, from 2500 rpm, and Tramwatt lowers the power of the processor and the GPU to stay under it. The fans follow a faster curve when it is hot. The panel shows their speed, in percent and rpm
- Battery health and charge cycles
- 80% charge limit on HP laptops that have it in the BIOS. On others, a reminder at 80%
- Closes Intel Graphics Software on battery if you want. On my laptop this is the one that kept the RTX awake
- Keeps the PC awake when you need it
- Hover a setting and the panel tells you what it does

![panel on AC](docs/ac.png)

It follows the Windows light and dark theme.

![light theme](docs/light.png)

## How much I gain

Tested on my HP OMEN MAX 16 (16-ah0xxx): Core Ultra 9 275HX, RTX 5090 Laptop, 64 GB of RAM, 2560x1600 OLED 240 Hz screen, 83 Wh battery (75 Wh left when full), Windows 11.

On battery, screen at 60 Hz and 76% brightness, OMEN Gaming Hub in Eco mode, only a chat app open:

| | Draw | Full charge lasts |
|---|---|---|
| Windows alone, just after boot | 53 to 62 W | about 1h20 |
| Windows alone, later | 27 to 28 W | about 2h40 |
| GPU asleep with Tramwatt | 11 to 12 W | about 6h20 |

The hours are calculated from the draw, I did not empty the battery each time. On my laptop Intel Graphics Software was the one keeping the RTX awake, so turn on its switch in the panel (it is off by default). If nothing wakes your GPU, you will gain much less.

It is the only laptop I tested. Tell me if it works on yours.

## Install

You need Windows 11 and a laptop with an NVIDIA GPU. Without one the rest still works.

Download `Tramwatt.exe` from the [releases](https://github.com/Trameur/tramwatt/releases), put it where you want and run it. It is not signed, so Windows can show a warning the first time.

Or build it yourself: get the code, run `build.cmd`, then `bin\Tramwatt.exe`. It uses the compiler already in Windows, nothing to install.

One small exe. No service, no driver, no account, no network.

## Good to know

- An app that is already open keeps the GPU until you close it and open it again
- If your laptop is set to use only the NVIDIA GPU (MUX switch, discrete mode), the GPU drives the screen and can not sleep. Use hybrid mode
- AMD Radeon laptop GPUs are not supported, the GPU part of the panel is hidden
- The app of your laptop brand can lock turbo, OMEN Gaming Hub does it in Eco mode. The panel says it when it happens. Pick another mode in that app, and if nothing changes, end it in Task Manager and open it again
- AI tools that use CUDA are not blocked
- To let an app use the GPU on battery, put a `#` in front of its line in the list (the link in the panel)
- It never disables the GPU in Device Manager. I tried, my laptop went up to 42 W
- The 80% limit changes a BIOS setting, so Windows asks for admin rights. If you change it in the BIOS yourself, the panel does not see it
- Fans and HP power modes are only on the one board I tested. No custom fan curve yet
- The GHz slider is for long work on all the cores. This processor ignores the frequency limit of Windows, so Tramwatt lowers the watts until the speed is right. It takes about 30 seconds, and with one or two busy cores it can go faster than your number
- With a fan cap the processor gives power first, down to 45 W in a game, then the GPU clock goes down. When the GPU is already slow the processor can go to 35 W. If it is still too hot (96°C, or 86°C for the GPU) the fans go over your number until it is fine again. When it is already loud, it needs about one minute to come down. All the way to the right means no cap
- Without OMEN Gaming Hub this laptop keeps its fans at about 3800 rpm, even with the processor at 100°C. Tramwatt makes them go up to 6000 rpm on AC. If it closes, the laptop takes its fans back after about two minutes
- With turbo on, the processor still goes to 95 to 100°C in a heavy game. With HP power modes, Tramwatt first lowers the processor power step by step. If it still stays at 100°C for 30 seconds, turbo is paused and you fall to about 2.2 GHz, so in long heavy work a custom limit is better: at 90 W mine held 3.5 GHz and stayed at 84 to 94°C
- HP power modes need admin rights once. It puts a locked copy in Program Files and four scheduled tasks. Turn the switch off to remove them. After an update, turn it on again
- OMEN Gaming Hub in Eco mode also writes a 60 FPS limit in the NVIDIA settings, and it stays when you close the app. Check Max Frame Rate in the NVIDIA app

Settings are in `%APPDATA%\Tramwatt`. Use Quit before you delete the app, so your apps get their old GPU setting back.

## License

MIT
