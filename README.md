# Porthole

[![CI](https://github.com/lambidu/porthole/actions/workflows/ci.yml/badge.svg?branch=dev)](https://github.com/lambidu/porthole/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Porthole turns an old Android tablet or phone into an always-on desk display for your PC. A
small server on the PC collects data, such as CPU, memory, GPU and Docker containers, and
draws it as a grid of widgets. The device plugs in over USB and shows that grid full screen.
Taps on the device go back to the server, so the display can also start, stop and restart
things.

Nothing on the display is hard-coded. Data sources, widgets, layouts and themes are plain files
in a data folder. Edit a file and the display updates live, with no rebuild and no restart.

> **Status: early.** The Display, the system metrics and the Docker panel work, and the Admin
> places, moves and resizes widgets. The rest of the Admin, the kiosk app, running as a service
> and Windows/macOS support are still to come. See [ROADMAP.md](ROADMAP.md).

## How it works

```
Android device                                PC
┌──────────────────────┐   USB (adb reverse)   ┌──────────────────────────────────────┐
│ full-screen WebView  │ ───────────────────▶  │ Porthole server (.NET, Blazor Server)│
│ http://localhost:5090│ ◀── live updates ───  │  ├─ Display  127.0.0.1:5090          │
└──────────────────────┘                       │  ├─ Admin    127.0.0.1:5091          │
                                               │  └─ data/  providers, widgets,       │
                                               │            layouts, themes           │
                                               └──────────────────────────────────────┘
```

- **The device needs nothing but a WebView.** `adb reverse tcp:5090 tcp:5090` makes the PC's
  Display reachable as `localhost:5090` on the device. No Wi-Fi or network setup is involved.
- **The server does all the work.** The Display is a Blazor Server page. The server renders
  it, keeps a live connection to the device, and sends only what changed.
- **Only the Display is ever forwarded to the device.** The Admin runs on its own port, which
  the device cannot reach. Both check the `Host` and `Origin` of every request, so other web
  pages on the PC cannot drive them.

## The building blocks

Everything lives in the data folder, next to the executable by default:

| Folder | What it holds |
|---|---|
| `providers/` | where data comes from: a file, a command or an HTTP API, read on an interval |
| `widgets/` | how one piece of data is drawn, built from Bootstrap components |
| `layouts/` | a grid, and which widget shows which data in which cells |
| `themes/` | Sass variables and overrides, compiled to CSS |

### Providers

A provider declares its **outputs** once (its contract). It then has one or more
**implementations**, for example one per OS or one per GPU vendor. The first implementation
that fits the machine is used. Here is CPU use on Linux:

```xml
<Provider name="cpu">
  <Output name="total" shape="Metric" unit="%" max="100" />
  <Implementation os="linux" type="file" interval="2s">
    <File path="/proc/stat" />
    <Fill output="total">
      <Regex pattern="^cpu\s+(?&lt;user&gt;\d+)\s+(?&lt;nice&gt;\d+)\s+(?&lt;system&gt;\d+)\s+(?&lt;idle&gt;\d+)" />
      <Value>100 * (1 - rate(idle) / rate(user + nice + system + idle))</Value>
    </Fill>
  </Implementation>
</Provider>
```

Each output has a **shape**: a Metric (a number, with its history), a Table (rows and
columns) and so on. A provider runs only while something on screen uses it.

A provider can also declare **actions**, such as Docker's start, stop and restart. An action
runs as a request on the provider's connection or as a command. Arguments are always passed as
single values, never through a shell. Destructive actions ask for a second tap.

### Widgets

A widget is written much like Razor markup. Elements are components from the kit
([Blazorify.Bootstrap](https://www.nuget.org/packages/Blazorify.Bootstrap)) and `{…}` binds
data:

```xml
<Widget name="metric" accepts="Metric">
  <p:Param name="title" type="text" default="" />
  <BuiCard Class="h-100">
    <BuiCardBody>
      <BuiText Class="small text-body-secondary">{settings.title}</BuiText>
      <BuiText Class="fs-3">{round(value)} {unit}</BuiText>
    </BuiCardBody>
  </BuiCard>
</Widget>
```

A widget never names a provider. It accepts a shape, so the same widget can show a CPU,
a GPU or a temperature. A few `p:` elements handle what markup alone cannot: `p:Each`
repeats, `p:Group` groups rows, `p:If` shows conditionally, and `p:Param` declares a setting.
Widgets can use only a safe subset of the kit: no URLs, no raw markup, no styles, and no
scripts.

### Layouts

```xml
<Layout name="main" columns="24" rows="18">
  <Placement widget="metric" output="cpu.total" x="0" y="0" w="6" h="3">
    <Setting name="title">CPU</Setting>
  </Placement>
  <Placement widget="container-groups" output="docker.containers" x="6" y="0" w="18" h="18">
    <Setting name="stop">docker.stop(container: row.id)</Setting>
  </Placement>
</Layout>
```

The grid stretches to fill the screen. A placement says which output it shows and fills in the
widget's settings, including which action a button runs.

## What ships

- **System metrics (Linux):** CPU, memory, load average, and NVIDIA GPU load, VRAM and
  temperature through `nvidia-smi`.
- **Docker:** containers grouped by compose project, with how many of each are running.
  Tap a project to see its containers. Start, stop and restart a container, or a whole
  project.
- **A dark default theme.**

## Running it

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download), and `adb` on the PC.
The Docker panel also needs access to `/var/run/docker.sock`, and the `docker` CLI for
project actions.

```sh
dotnet run --project src/Porthole
```

Open `http://localhost:5090/` in a browser to see the Display. To show it on a device:

```sh
adb reverse tcp:5090 tcp:5090
```

Then open `http://localhost:5090/` in a full-screen browser or WebView on the device. While the
server runs, it does this forwarding itself for every device adb sees.
Android System WebView 95 and later is known to work. A kiosk app that opens it on boot is
planned.

Settings live in `src/Porthole/appsettings.json`, under `Porthole`, and can be overridden on
the command line, for example `--Porthole:Display:Port 5100`. The settings are the Display and
Admin addresses, the data folder, extra folders to look for tools in, and the layout to show.

### Running it as a service

On Linux, a systemd user service starts Porthole when you log in and restarts it if it stops.
Take a build from the [releases page](https://github.com/lambidu/porthole/releases), which needs
the [ASP.NET Core 10 runtime](https://dotnet.microsoft.com/download), or publish one yourself:

```sh
# from a release
mkdir -p ~/.local/share/porthole/app
tar xzf porthole-<version>.tar.gz -C ~/.local/share/porthole/app --strip-components=1
# or from the source
dotnet publish src/Porthole -c Release -o ~/.local/share/porthole/app
```

Then install and start the service:

```sh
mkdir -p ~/.config/systemd/user
cp ~/.local/share/porthole/app/porthole.service ~/.config/systemd/user/
systemctl --user daemon-reload
systemctl --user enable --now porthole
```

The service keeps its data folder in `~/.local/share/porthole/data`, so an update replaces the
app and keeps your layouts and devices. To update, unpack or publish again and run
`systemctl --user restart porthole`. Releases follow semantic versioning; previews of what is on
`dev` are published as pre-releases. To start it at boot rather than at login, run
`loginctl enable-linger`.

A service does not get your desktop's `PATH`. If `adb`, `nvidia-smi` or `docker` live
somewhere other than `/usr/bin` or `/usr/local/bin`, list their folders under `Porthole:Tools`
in `appsettings.json`, for example `"Tools": [ "/opt/android/platform-tools" ]`.

While it runs, the server forwards every device adb sees to the Display as the device appears,
so a device that is replugged or reset shows the Display again by itself.

## Development

```sh
dotnet build src/Porthole.slnx
dotnet test src/Porthole.slnx
```

| Project | What it is |
|---|---|
| `src/Porthole` | the host: settings, both web apps, the shipped data folder |
| `src/Porthole.Engine` | providers, expressions, widgets, layouts, themes, the definition store |
| `src/Porthole.Display` | the page the device shows |
| `src/Porthole.Admin` | the page on the PC for editing layouts (in progress) |

The full design, including the vocabulary used in the code, is in [SPEC.md](SPEC.md). What
is built and what comes next is in [ROADMAP.md](ROADMAP.md).

## Contributing

Contributions are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md); AI assistants should
read [AGENTS.md](AGENTS.md). Everyone follows the [code of conduct](CODE_OF_CONDUCT.md), and
security problems are reported as [SECURITY.md](SECURITY.md) describes.

## License

[MIT](LICENSE)
