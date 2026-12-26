# Tramwatt

A tiny tray app for gaming laptops. Longer battery when you unplug, more power in games, less fan noise, and you decide how it does it.

![panel on AC](docs/ac.png)

- **Unplugged:** the NVIDIA GPU really sleeps. My laptop went from 27 W doing nothing to 11 W, so about 6 hours and not 2h40
- **In games:** full GPU power without the app of the brand, 172 W and not 95 W on mine
- **Quiet:** pick the loudest fan speed you accept, Tramwatt finds the best performance that fits under it
- **Light:** one exe under 100 KB, under 0.1% of the processor in the background. No driver, no account, no network, nothing to install

The battery and screen parts are made for any laptop with an NVIDIA GPU. The fans and the power modes work on the HP OMEN MAX 16 only for now, see [what works where](#what-works-where).

## Pick the noise, it finds the power

Laptop modes ask you to choose between quiet and fast, and you never know how loud it will be. Here you start from the noise.

Put the fan cap where you want, from 2500 to 6000 rpm. Then play. Tramwatt reads the temperatures all the time and balances the processor and the GPU by itself:

1. It gets too hot for this fan speed: power goes down, not fans up
2. The processor gives its power first, because in a game the GPU makes the frames. The GPU clock only goes down after
3. It gets cooler: the power comes back step by step, until it sits just under the limit

So you get close to the most your laptop can do at this noise. It works in all the modes, and the panel shows what it is doing, for example `Now: processor 45 W, GPU 1950 MHz`.

What I measured with the processor and the GPU both at 100%, much harder than a game:

| Fan cap | Processor | GPU |
|---|---|---|
| 2500 rpm | 35 W | 60 to 80 W |
| 3000 rpm | 35 W | 75 to 93 W |

With only the processor working, 2500 rpm still gives 45 to 50 W and 3.1 to 3.2 GHz on all the cores.

Safety comes first. If it stays too hot (96°C, or 86°C for the GPU) the fans go over your number until it is fine again.

## Longer battery

![panel on battery](docs/battery.png)

I wanted to use my big laptop on my lap. Doing nothing it was eating 27 to 62 W, because one small app kept waking the RTX.

- Shows if the NVIDIA GPU is awake, and which app woke it
- On battery, sends these apps to the integrated GPU. Plug the charger and they get their old setting back
- Lowers the screen rate when you unplug, puts it back when you plug
- Closes Intel Graphics Software on battery if you want. On my laptop this is the one that kept the RTX awake
- Real power draw, time left, and the last hour as a chart
- Battery health, charge cycles, and an 80% charge limit on HP laptops that have it in the BIOS. On others, a reminder at 80%

Screen at 60 Hz and 76% brightness, OMEN Gaming Hub in Eco mode, only a chat app open:

| | Draw | Full charge lasts |
|---|---|---|
| Windows alone, just after boot | 53 to 62 W | about 1h20 |
| Windows alone, later | 27 to 28 W | about 2h40 |
| GPU asleep with Tramwatt | 11 to 12 W | about 6h20 |

The hours are calculated from the draw, I did not empty the battery each time. If nothing wakes your GPU, you will gain much less.

## More power in games

- Performance mode gives the GPU its full power, 172 W and not 95 W in my test
- The fans follow a faster curve when it is hot, up to 6000 rpm. Alone, this laptop stays at about 3800 rpm even with the processor at 100°C
- When the processor stays too hot, its power goes down step by step before turbo is paused
- CPU and GPU power, temperatures, fan speed and real CPU speed in the panel. On my laptop Task Manager stays at 2.30 GHz even when turbo works

## Make it yours

Everything is in one panel, and changes apply right away. Hover a setting and it tells you what it does.

| Setting | Choices |
|---|---|
| Power mode | Saver, Balanced, Perf or Custom |
| Fan cap, all modes | 2500 to 6000 rpm, all the way to the right means no cap |
| Processor power, long load and short burst | 35 to 160 W |
| Processor speed, long load | a target in GHz, or no limit |
| Turbo | on or off, one choice for battery and one for AC |
| Screen rate | one for battery, one for AC |
| Brightness | one for battery, one for AC |
| Apps that can use the GPU on battery | your own list |
| Charge limit, never sleep, start with Windows | on or off |

It follows the Windows light and dark theme.

![light theme](docs/light.png)

## What works where

| | Where |
|---|---|
| GPU sleep, screen, brightness, turbo, battery | Windows 11 with an NVIDIA GPU. Without one the GPU part is hidden, the rest still works |
| CPU temperature | Intel laptops that share it. Click SHOW once, Windows asks for admin rights |
| 80% charge limit | HP laptops that have it in the BIOS |
| Fan cap, fan speed, full GPU power, Custom mode | HP OMEN MAX 16 (board 8D41), on AC, with "HP power modes" on |

I tested on one laptop, my HP OMEN MAX 16 (16-ah0xxx): Core Ultra 9 275HX, RTX 5090 Laptop, 64 GB of RAM, 2560x1600 OLED 240 Hz screen, 83 Wh battery (75 Wh left when full), Windows 11. Tell me if it works on yours.

## Install

Download `Tramwatt.exe` from the [releases](https://github.com/Trameur/tramwatt/releases), put it where you want and run it. It is not signed, so Windows can show a warning the first time.

It lives in the tray. The number is your battery. Click it to open the panel.

Or build it yourself: get the code, run `build.cmd`, then `bin\Tramwatt.exe`. It uses the compiler already in Windows, nothing to install.

To start:

1. If you have Intel Graphics Software, turn on its switch in the panel. It is off by default
2. On an OMEN MAX 16, close OMEN Gaming Hub and turn on HP power modes. Windows asks for admin rights once
3. Move the fan cap until the noise is fine for you

## Good to know

**GPU and battery**

- An app that is already open keeps the GPU until you close it and open it again
- If your laptop is set to use only the NVIDIA GPU (MUX switch, discrete mode), the GPU drives the screen and can not sleep. Use hybrid mode
- AMD Radeon laptop GPUs are not supported
- AI tools that use CUDA are not blocked
- To let an app use the GPU on battery, put a `#` in front of its line in the list (the link in the panel)
- It never disables the GPU in Device Manager. I tried, my laptop went up to 42 W
- The 80% limit changes a BIOS setting, so Windows asks for admin rights. If you change it in the BIOS yourself, the panel does not see it

**Fans and power, OMEN MAX 16**

- The fan cap is new. I tested it with heavy loads, not yet with hours of a real game
- In a game the processor goes down to 45 W before the GPU slows down, and to 35 W when the GPU is already slow. When it is already loud, it needs about one minute to come down
- The GHz target is for long work on all the cores. This processor ignores the frequency limit of Windows, so Tramwatt lowers the watts until the speed is right. It takes about 30 seconds, and with one or two busy cores it can go faster than your number
- With turbo on and no cap, the processor still goes to 95 to 100°C in a heavy game. If it stays at 100°C for 30 seconds, turbo is paused and you fall to about 2.2 GHz. For long heavy work use a cap or a custom limit: at 90 W mine held 3.5 GHz and stayed at 84 to 94°C
- HP power modes put a locked copy in Program Files and four scheduled tasks. Turn the switch off to remove them. After an update, turn it on again
- If Tramwatt closes, the laptop takes its fans back after about two minutes
- No custom fan curve yet

**OMEN Gaming Hub**

- In Eco mode it can lock turbo. The panel says it when it happens. Pick another mode in that app, and if nothing changes, end it in Task Manager and open it again
- In Eco mode it also writes a 60 FPS limit in the NVIDIA settings, and it stays when you close the app. Check Max Frame Rate in the NVIDIA app

Settings are in `%APPDATA%\Tramwatt`. Use Quit before you delete the app, so your apps get their old GPU setting back.

## License

MIT
