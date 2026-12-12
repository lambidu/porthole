# Spec

An always-on desk display. A server on the PC gathers data from providers (the system, Docker,
feeds) and serves a grid of widgets, which are arranged in an admin UI on the PC. An old Android
device on USB shows that grid full screen and sends taps back to the server.

This file covers what we build, what we leave out, and in what order. Anything marked
**open** is not decided yet.

## Requirements

- **The device:** any Android device (API 23 or later) connected to the PC by USB with adb
  enabled. adb over USB is the only transport.
  - Assume the device is old and weak. Its WebView must run Blazor Server's script (a WebSocket
    and modern JavaScript). Android System WebView 95 is proven to keep a live circuit, ticks and
    taps both ways; older versions are untested.
  - Assume it is offline: no Wi-Fi, and nothing reachable but the one forwarded port. Its
    own clock is not trusted.
  - Assume it is always on USB power, which may not fully keep up with the screen.
- **The PC:** any OS that .NET 10 runs on (Linux, Windows, macOS), with adb available.
  - adb is a prerequisite: Porthole uses the adb on `PATH` and, if there is none, says how to
    install it. Shipping or downloading adb may come later.
  - Anything OS-specific lives in a provider's implementations, not in the engine: one
    provider has an implementation per OS (see Providers).

## Shape

```
Device: kiosk app ── WebView ── http://localhost:5090/
   │  USB, adb reverse tcp:5090 tcp:5090
PC:  Porthole server (.NET 10, Blazor Server)
        ├─ 127.0.0.1:5090   Display: the grid, full screen; the only port forwarded
        ├─ 127.0.0.1:5091   Admin: layouts, definitions, approvals; never forwarded
        └─ providers        system, Docker, feeds …
```

- **The server does all the work.** It reads the providers, keeps the history, renders both UIs
  and runs the actions. The device's WebView receives HTML over Blazor Server's connection,
  and sends back taps; it holds no logic and no state.
- **The Admin and the Display are two views of one layout.** Saving in the Admin updates the
  Display live.
- **The Admin and the Display listen on separate ports by default,** so the device can reach
  the Display and never the Admin (see Security). Both addresses are settings.
- **The PC's clock is the only clock.** Every time shown comes from the server.
- **Both UIs are Blazor Server.**

## Architecture

The core rule: **adding or changing a provider, a widget, a layout or a theme never needs a
recompile or a restart.** The server is a generic engine. Everything else is a definition
file it loads live. Only a new version of the kit itself needs a restart, because the kit
is reflected once at startup.

| Definition | What it is |
|---|---|
| Provider | how to fetch data, how to turn it into outputs, and the actions it offers |
| Widget | a tree of kit components bound to one shape |
| Layout | a grid, and the widgets placed on it with their bindings |
| Theme | Sass variables and overrides |
| Pack | a manifest that bundles any of the above for sharing (later) |

Only the engine and the kit are code.

### Ubiquitous language

The code, the definition files and the UI use these names, and only these.

| Term | Meaning |
|---|---|
| Provider | a definition: a contract plus implementations |
| Contract | the part of a provider written once: its outputs with their shapes, and its actions |
| Implementation | one way of fulfilling a contract, for one OS or one piece of hardware |
| Provider type | how an implementation fetches: `file`, `command` or `http` (compiled into the engine) |
| Output | one named value of a provider, of one shape, addressed as `provider.output`, such as `cpu.total` |
| Shape | the form an output's value takes and a widget accepts: Metric, Items, Table, Status |
| History | an output's recent values, kept in memory |
| Action | a named operation a provider declares, such as `docker.restart` |
| Display action | an action that changes only what one Display shows, such as `open` |
| Provider host | the part of the server that runs every provider |
| Runner | the provider host's worker for one provider: it fetches, extracts and stores |
| Kit | the compiled component library widgets are built from (Blazorify.Bootstrap, Charts) |
| Engine element | a `p:` element in a widget that is not a kit component: `Each`, `Group`, `If`, `Param` |
| Group | rows of a Table that share a value, such as containers of one compose project, shown together and opened or closed on the Display |
| Widget | a definition: a tree of kit components and engine elements bound to one shape |
| Param | a setting a widget or provider declares, with a type and a default |
| Placement | a widget placed on a layout, with its cells, its output and its settings |
| Setting | a placement's value for one of its widget's params |
| Data context | what a widget's expressions can read: the output's fields, `settings`, `now`, and the current row |
| Expression | the small language used in bindings, conditions and calculations |
| Layout | a grid and its placements |
| Theme | Sass variables and overrides, compiled to CSS |
| Pack | a manifest that bundles definitions for sharing |
| Approval | the owner's consent to a definition that runs commands or write actions, tied to its content |
| Display | the page the device shows: one layout, full screen; port 5090 by default |
| Admin | the page on the PC where layouts are edited and definitions are tried out; port 5091 by default |
| Draft | the moves and resizes made in the Admin and not yet saved to the layout's file |
| View state | what was changed on a placement from the Display and is kept on the PC, such as its pins |
| Device | an Android device that shows the Display over adb, known by its serial, named in the Admin, with a layout of its own |
| Screen | the area the Display has to draw in, in CSS pixels, as the device's browser measures it |

### Storage

- **Every definition is an XML file** in the data folder: `providers/`, `widgets/` and
  `layouts/`, plus `.scss` files in `themes/`. The folders are watched and a change is applied
  live. Files can be edited by hand, diffed and shared.
- **The Admin writes the same files.** Writes are atomic (a temporary file, then a rename).
- **The watcher debounces.** Editors save through temporary files and renames, so events are
  collected for a short moment and each file is read once. A file whose content hash matches
  what the server last wrote or loaded is ignored, so the server's own writes are not applied
  twice.
- **A conflict is shown, not merged.** If a layout file changes on disk while the Admin has
  unsaved edits to it, the Admin says so and offers to reload or overwrite.
- **An XSD for providers and layouts** gives editors validation and autocomplete. Widgets are
  validated against the kit at load time.
- **History is kept in memory,** in a fixed-size buffer per Metric output. How much is kept is
  a setting in the Admin, with a default, a cap and a per-output override; their values are
  chosen once real widgets have been measured. It is lost on restart. Storing history on disk (SQLite) is left
  until it is needed.
- **Approvals are kept in `approvals.xml`** in the data folder: each one names a file and its
  content hash.
- **View state is kept in `state/`** in the data folder, one JSON file per placement, named
  after its output and widget (`docker.containers.container-groups.json`). It is not a
  definition: it is not watched, and nobody edits it by hand.
- **The data folder** is next to the executable by default, and configurable.

### Data shapes

Shapes are the contract between providers and widgets.

- **Each output declares its shape,** and each widget declares the shape it accepts.
- **The Admin offers only widgets that fit,** so a gauge can show a temperature but not a news
  feed. A Table output declares its columns, and a widget may require some of them.
- **The set of shapes is small, fixed, versioned and compiled in.**

| Shape | Fields in the data context | Examples |
|---|---|---|
| Metric | `value`, `unit`, `max` (optional), `history` | CPU %, VRAM, a temperature |
| Items | `items`, each with `title`, `time`, `link`, `severity`, `detail` | feed posts, CVEs, log errors |
| Table | `rows`, each with the declared columns | containers |
| Status | `state` (ok, warning or failing), `label` | a container's health |

Every output also carries its state: **waiting** (no data yet), **fresh**, or **stale** (the
last fetch failed, or no new value arrived for three intervals), with the error if there is
one. Widgets show waiting and stale outputs as such.

### Providers

- **Compiled into the engine: a few generic provider types.**
  - `http`: requests to a URL, a Unix socket or a Windows named pipe, which covers Docker's
    API. Reads JSON, XML, RSS or Atom.
  - `command`: run a command and read its output, for example `nvidia-smi`.
  - `file`: read a file, for example `/proc/meminfo`.
  - A streaming variant of `http`, for Docker's events and container logs (later).
- **A provider definition is a contract plus implementations.**
  - The contract is written once: the outputs, each with its name and shape (and a Table's
    columns), and the actions with their parameters.
  - Each implementation names the OS it runs on (`os="linux"`, or a list such as
    `os="linux,macos"`; none means any) and the tools it requires. It also names a provider
    type, that type's settings (URL, command, path) and an interval, and the extraction rules
    that fill each output: JSONPath, XPath, regex or CSV, followed by an expression such as a
    rate.
- **The provider host picks the first implementation** whose OS and requirements match the
  machine. A required tool is looked up on the server's tool path. Layouts and widgets bind to
  the contract only, so a layout works unchanged on Linux, Windows and macOS. If no
  implementation fits, the Admin shows the provider as not available on this machine.
- **A provider can declare params** (`p:Param`, as widgets do), such as a feed's URL or a
  container filter, and use them as `{params.url}`. A provider that fills them in names its
  base with `from`:

  ```xml
  <Provider name="hacker-news" from="feed">
    <Set name="url">https://news.ycombinator.com/rss</Set>
  </Provider>
  ```

  It is a provider like any other, with its own runner, so `hacker-news.items` works like
  `cpu.total` and every placement shares one fetch. The Admin creates these files. Params are
  single values, under the same rules as action arguments. Filling in params needs no new
  approval; when the base is approved, the Admin shows which params it takes.
- **The same mechanism covers hardware.** For example, `gpu` has an `nvidia-smi` implementation
  and, after it, a `rocm-smi` one.
- **The system metrics and Docker are definitions too,** not code. Porthole ships them.
- **The provider host runs a runner for every provider that a layout uses,** and starts or
  stops runners live as layouts change.
  - Each runner polls on its interval, keeps the latest value and history of each output, and
    notifies subscribers when a value changes.
  - A failing provider shows its error in its widgets and does not affect the others.

### Expressions

One small language, written in-house, is used in bindings (`{row.name}`), conditions
(`row.state == 'running'`) and calculations (`rate(idle)`). It is deliberately limited, so it
is safe to evaluate over data fetched from anywhere.

- **It can read** paths in the data context (`row.name`, `csv[2]`) and literals (numbers,
  strings, booleans).
- **Its operators** are arithmetic (`+ - * /`), comparison (`== != < <= > >=`), logic
  (`and or not`) and the conditional `a ? b : c`.
- **Its functions** are an allowlist in the engine. Functions are added when a real definition
  needs one, each with its tests. The first set:
  - `rate(x)`, the change per second between samples. It keeps the previous sample per runner
    and treats a counter that went down (a wrap or reset) as no rate.
  - `round(x, digits)`, `min`, `max`, `clamp(x, lo, hi)`, `percent(part, whole)`.
  - `bytes(n)` (`1.2 GiB`), `duration(s)` (`3h 12m`), `ago(time)` (`5 min ago`).
  - `a ?? b`, a fallback when a value is missing.
  - `trim(text, chars)`, to drop characters from both ends, such as the `/` Docker puts before
    a container's name.
  - `concat(a, b, …)`, values joined as text.
  - `count(list)`, how many rows there are, and `count(list, field, value)`, how many have that
    value, such as running containers.
- **Some functions may later be restricted** to some places, for example kept out of
  definitions that come from a pack.
- **Formatting** follows a colon: `{value:0.0}`, `{now:HH:mm}`. It uses the invariant culture
  unless the layout names one, and the PC's time zone.
- **It cannot** reach .NET types, call methods, assign, loop or touch the file system or the
  network.

### Widgets and the kit

- **The kit is Blazorify.Bootstrap, plus Blazorify.Charts for charts.** At startup the kit
  registry reflects over the kit assemblies and collects the components and parameters
  widgets may use (see Security for what is excluded).
- **A few engine elements sit beside the kit,** for what markup alone cannot do: `p:Each`
  repeats its children for every item or row, `p:Group` repeats its children for every group
  of rows that share a value (`<p:Group in="rows" by="row.project" as="group">`, with
  `group.key`, `group.rows`, `group.count` and `group.open`; an optional `sort` expression orders
  the groups, by key among equals), `p:If` shows its children when a
  condition holds, `p:Confirm` inside an element bound to a destructive action is what that
  element says while it waits for the second tap,
  and `p:Param` declares a setting of the widget with its type (`text`, `number`, `bool`,
  `choice`, `color` or `action`) and its default. The Admin edits each param with an editor for
  its type.
- **A widget definition is a tree of kit components,** written much like Razor markup:
  - An element names a component.
  - An attribute sets a parameter, converted to the parameter's type (a string, a number, a
    boolean or an enum).
  - Child elements become `ChildContent`. A child element named after one of the component's
    `RenderFragment` parameters fills that fragment instead (`<Header>…</Header>`), as in Razor.
    Once any named fragment is used, `ChildContent` must be written out too. If a parameter and
    a kit component share a name, the parameter wins and the Admin flags it. Typed fragments
    (`RenderFragment<T>`) come later; `p:Each` covers repeating.
  - `{...}` is an expression over the data context.
  - The renderer builds the tree with `DynamicComponent`.
- **A widget is generic over its shape.** It never names a provider. Anything provider-specific,
  such as which action a row's button runs, is a param of type `action`, and the placement
  fills it in.
- **A widget the kit cannot express** needs a new kit component, added in code.
- **Kit compatibility.**
  - Porthole pins one kit version, which changes only when Porthole is upgraded.
  - The kit follows semantic versioning: removing or renaming a component or parameter is a
    major version.
  - A widget may state the kit version it was written for (`kit="1.3"`). On a major mismatch
    the Admin warns.
  - A widget that uses a missing component or parameter fails validation alone. Its
    placements show an error in their cells, the Admin names the element and attribute, and
    every other widget keeps working.

```xml
<Widget name="gauge-with-trend" accepts="Metric">
  <p:Param name="title" type="text" default="" />
  <Card>
    <CardHeader>{settings.title}</CardHeader>
    <CardBody>
      <Progress Value="{value}" Max="{max}" />
      <Text Size="Large">{value:0} {unit}</Text>
    </CardBody>
  </Card>
</Widget>
```

The component and parameter names above are illustrative; the real ones are whatever the kit
defines.

### Actions

- **A provider declares its actions in a reserved `<Actions>` section** of its contract, each
  with a name and parameters. Each implementation says how it runs each action: a request on
  its connection (such as Docker's socket) or a command.
- **A widget triggers an action only through a param of type `action`,** such as
  `OnClick="{settings.rowAction}"`. The placement sets it to an action of the provider it binds
  to, with arguments taken from the data context: `docker.restart(container: row.id)`. The
  Admin offers only that provider's actions.
- **A destructive action is confirmed with a second tap.** The contract marks it
  (`destructive="true"`). The first tap turns the element into its `p:Confirm`, or else
  "Tap again to stop", for about 3 s, and only a second tap in that time runs the action. A
  placement setting can turn the confirmation off.
- **Nothing is sent from the device but the click.** In Blazor Server the event handler runs on
  the server, which already knows the action bound to that element and resolves its arguments
  from its own data. The server runs only actions declared in provider definitions.
- **Arguments are always single values.** In an HTTP path an argument is URL-escaped, so it
  cannot add segments (`../`). In a command it is one argument and is never split or passed to
  a shell.
- **Display actions** change only what one Display shows:
  - `open(widget)` shows another widget as a panel over the grid. The panel is bound to the same
    output, and the tapped row is in its data context as `selected`.
  - `close` closes the panel. A panel also closes on its own after a timeout set in the layout.
  - `toggle(key)` opens or closes something, such as a group (`toggle(group.key)`) or a row's
    menu (`toggle(concat('menu ', row.id))`). What is open is in the data context as `open`,
    so `open[key]` is true for it.
  - `pin(key)` pins or unpins something, such as a group (`pin(group.key)`). Pins are in the data
    context as `pinned`, so `pinned[key]` is true for a pinned key. Unlike the rest, pins are
    view state: kept on the PC and shared by every Display showing that placement.
  - A widget may set `OnClick` to a display action itself, since it changes nothing on the PC.
  - `next` and `previous` move between pages, once layouts have pages.
  - Apart from pins, this state lives in the circuit, so a reconnect starts again from the plain
    grid.
- **Timers belong to display actions only.** A widget may run a display action on a timer, such
  as cycling through items or rotating pages, at intervals of 1 s or more. Refreshing data is
  the provider's `interval`, not a widget timer, so every widget shares one fetch. Write
  actions are never run on a timer; a server-side schedule for them may come later.

### Layouts

- **A layout has a grid size,** for example 24 columns by 18 rows, and its placements. Each
  placement has its position and size in whole cells, counted from 0, the output it binds to,
  and its settings.
- **Placements are dragged and resized one cell at a time** in the Admin.
- **The grid stretches to fill whatever screen shows it.**
- **The Admin chooses the active layout.** The Display shows it, and changing it switches every
  Display live. A Display address can also name a layout, `/layout/{name}`, which overrides the
  active one.
- **Rotation comes with pages** (see Later), not with layouts. A layout chosen by schedule, such
  as a night layout, may come later.
- **Outputs are named `provider.output`** for now. Names that include a pack come with packs.

### Themes

- **A theme is a `.scss` file:** Bootstrap variables, plus any overrides.
- **Blazorify.Sass compiles it** and the server serves it as CSS. The device only receives CSS.
  In the first version a theme is compiled at startup; live reload comes later.
- **A layout's theme is picked in the Admin** from the themes in `themes/`. It is saved in the
  layout's `theme` attribute, and every Display showing the layout switches to it live.
- **The Admin is drawn with a theme of its own,** `admin`, which the picker does not offer.

### Security

There is no authentication: Porthole runs on one's own PC. That makes it important to state
what can reach what.

- **Two addresses, both settings, both on `127.0.0.1` by default.**
  - The Display defaults to port 5090. `adb reverse` forwards only Display ports (5090, or a
    device's own Display port), so the device and its apps can reach only a Display.
  - The Admin defaults to port 5091 and is never forwarded.
  - Each address is a host, a port and a base path: by default `/` for both, on their own
    ports.
  - **The owner may put both on the same host and port,** as long as their paths differ, for
    example the Display at `/` and the Admin at `/admin`. The Admin is then reachable from the
    device and any app on it. The Admin shows a lasting warning that says so, but allows it.
  - Binding to anything other than `127.0.0.1` is allowed too, with the same kind of warning:
    the Admin, or the Display's actions, become reachable from the network.
- **Both check `Host` and `Origin`** on every request and on the Blazor WebSocket, and accept
  only `localhost` or `127.0.0.1` on their own port. This stops a web page open in a browser on
  the PC from driving either UI (cross-site WebSocket or DNS rebinding).
- **The kit registry exposes only safe parameters.**
  - Allowed: strings, numbers, booleans and enums; `ChildContent`; and `EventCallback` and
    `EventCallback<MouseEventArgs>`, which can only be set to an action.
  - Excluded: anything that takes a URL or raw markup or style (`Href`, `Src`, `Style`, any
    `MarkupString`), unmatched-attribute capture (`AdditionalAttributes`), and event callbacks
    that carry a value.
  - Components with generic type parameters are excluded.
  - The kit's own interactive inputs are not available to widgets.
- **Data is always text.** Values from providers are rendered as encoded text, never as markup.
- **Commands and write actions need approval.**
  - A provider file that runs a command or declares a write action does not run until it is
    approved in the Admin.
  - The approval is tied to the file's content hash, so editing the file needs a new approval.
  - Read-only `file` and `http` providers run without approval.
  - The definitions Porthole ships come approved.

### Packs (later)

- **A pack is a manifest:** a name and version, the kit version it targets, and the definitions
  it bundles. The OSes and tools it supports follow from its providers' implementations.
- **Importing a pack shows everything it will run:** every command and every write action, each
  of which needs approval.
- **Outputs gain a pack in their name** (`pack/provider.output`), so two packs can both have a
  `cpu`.
- **A shared gallery of packs,** for example on the project's GitHub pages, may come later. It
  needs sandboxed providers first (see Later).

### Admin UI

- **It has a page each** for the layout, devices, definitions and approvals, reached from a
  sidebar.
- **It edits layouts:** it places, moves and resizes widgets, binds each to an output, fills in
  its settings, and previews the result as the Display will show it.
- **The preview draws at the device's screen and scales to fit the editor.** The Display
  reports its screen to the server when it loads and when it changes, so text and spacing wrap
  in the preview as they do on the device. Until a Display has reported, the preview draws at
  1280×800.
- **A gallery beside the layout lists the installed widgets.** A widget is dragged from it onto
  free cells and then bound to an output; only outputs whose shape the widget accepts are
  offered.
- **The layout's theme is picked on the same page.**
- **It shows every loaded definition** with its latest raw data, its extracted data or its
  error, so a new definition can be tried out live.
- **It lists devices.** Every device adb sees is listed with its serial and model. The owner
  names it and assigns it a layout, and can open that layout to edit it from there. Devices are
  kept in `devices.xml` in the data folder.
- **It lists definitions waiting for approval,** with every command and write action in each.
- **Saving updates the Display live.**

### API

- **Blazor Server needs no HTTP API.** Components read the provider host directly.

## How the server works

### Parts

| Part | Job |
|---|---|
| Definition store | loads, validates and watches every definition file, and keeps the last good version of each |
| Kit registry | reflects over the kit assemblies once at startup: the allowed components, parameters and their types |
| Provider host | runs one runner per provider in use, extracts its outputs and keeps their latest values and history |
| Action runner | runs a declared action with arguments the server resolved itself |
| Theme compiler | compiles a theme's `.scss` to CSS with Blazorify.Sass and serves it |
| Layout and widget renderers | the Blazor components that draw a layout's grid and each widget's tree |
| adb watcher | runs `adb reverse` for every device that appears |

### Startup

1. **The host starts** the Display and the Admin on their configured addresses
   (`127.0.0.1:5090/` and `127.0.0.1:5091/` by default). If both share a host and port, it
   serves them on one listener under their two paths, and refuses to start if the paths are the
   same. It finds its data folder. If an address is taken, it says so and exits.
2. **The server builds its tool path:** its own `PATH` plus the folders listed in its settings.
   A service does not inherit a desktop session's `PATH`, so tools such as `adb` and
   `nvidia-smi` are found this way.
3. **The kit registry reflects over the kit.**
4. **The definition store loads every file** in `providers/`, `widgets/` and `layouts/`, and
   validates each against its XSD and against the others: a widget's components and parameters
   against the kit registry, a layout's widgets and outputs against the loaded definitions. An
   invalid file is reported in the Admin and skipped; the rest still load.
5. **The provider host starts a runner for every approved provider** that a layout uses. A
   provider no layout uses does not run, except while it is open in the Admin.
6. **The theme compiler compiles the active theme.**
7. **The adb watcher starts** (`adb track-devices`). Each time a device connects, it runs
   `adb -s <serial> reverse tcp:5090 tcp:<port>`, where `<port>` serves that device's layout:
   a port of its own for a named device with a layout, or the Display's port, which shows the
   active layout, for any other. The device always loads `localhost:5090`; which layout it
   sees is decided only in the Admin. If adb is missing, the Admin says how to install it.

### A provider, from fetch to value

1. **The runner fetches** on its interval:
   - `file`: reads the file.
   - `command`: starts the process with an argument list and no shell, with a timeout and a
     cap on output size.
   - `http`: sends the request over TCP, a Unix socket or a named pipe.
2. **Each output's extraction rules run over the raw data** and produce a value of the
   output's shape. CSV follows RFC 4180, including quoted fields.
3. **The provider host stores the value** as the output's latest value, appends Metric values to
   the output's history, and stamps it with the server's time.
4. **Subscribers are notified,** but only if the value changed.
5. **On failure** the output keeps its last value, is marked stale, and carries the error. The
   runner backs off and tries again. One failing provider never stops another.

### The Display

- **`http://localhost:5090/`** opens a Blazor Server circuit and renders the active layout;
  `/layout/{name}` renders that layout instead.
- **The grid is a CSS grid** that fills the viewport: `repeat(columns, 1fr)` by
  `repeat(rows, 1fr)`. A placement at `x`, `y` with size `w`, `h` gets
  `grid-column: x+1 / span w` and `grid-row: y+1 / span h`, because CSS grid lines count from 1.
- **Each placement subscribes to its output.** When the value changes, only that placement
  re-renders, and Blazor sends only the changed DOM to the device.
- **Re-rendering is throttled per placement:** at most once per refresh interval (a layout
  setting, 2 s by default). Updates in between are coalesced, and the latest value is drawn at
  the end of the interval. Notifications reach the circuit through `InvokeAsync`.
- **Subscriptions end with the circuit.** When a circuit is disposed, its placements
  unsubscribe, so nothing leaks.
- **`now` ticks on its own.** A placement whose expressions use `now` re-renders once a second
  (or once a minute, if its format shows no seconds), independently of its output.
- **The theme's CSS is a `<link>` inside the rendered layout,** with a version in its URL. When
  the theme changes, the URL changes and the device loads the new CSS.
- **When a layout changes,** every circuit showing it re-renders it.
- **When the server restarts or the connection drops,** the page keeps retrying and reloads
  itself once the server is back, with no dialog.

### Rendering a widget

1. **The renderer walks the widget's element tree.** Every element is an allowed kit component
   or an engine element; the definition store has already checked this.
2. **Expressions are evaluated against the data context:** the output's fields, the
   placement's settings, `now`, and, inside `p:Each`, the current item or row.
3. **Attribute strings are converted to the parameter's type.** The conversions are cached per
   widget definition, so they are not repeated on every render.
4. **Each component is rendered with `DynamicComponent`.** Child elements are passed as its
   `ChildContent` render fragment.
5. **An error in one widget** (a missing value, a failed conversion) draws a small error state in
   that placement's cells only.

### A tap, from device to action

1. **The device reports a click on an element.** In Blazor Server that is all a client can send:
   it cannot name an action or pass arguments.
2. **The element's action is looked up on the server:** the placement's setting for the
   param, for example `docker.restart(container: row.id)`. The arguments are resolved from the
   server-side data context, so the device cannot change them.
3. **The action runner runs the action** with the chosen implementation, and the result
   appears as a brief success or error mark on the placement.
4. **A display action** (`open`, `close`) changes only what that circuit shows.

### Editing in the Admin

1. **The Admin reads the same definitions** and renders the same widgets, inside an editor
   grid.
2. **A move, a resize or a settings change updates the layout in memory.** Saving writes the
   layout file atomically.
3. **The definition store loads the saved layout and notifies** every circuit showing it. The
   device updates within one refresh interval.
4. **Editing a provider or widget file by hand** works the same way: on save it is reloaded and
   validated, and if it is invalid the last good version stays in use and the error is shown.
   An edited provider that needs approval stops until it is approved again.

## Examples

These sketches show what each kind of definition looks like. The syntax is not final.

**A provider with an implementation per OS.** CPU use: a rate between two samples of
`/proc/stat` on Linux, a CIM query on Windows, and `top` on macOS:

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

  <Implementation os="windows" type="command" interval="2s">
    <Command program="powershell">
      <Arg>-NoProfile</Arg>
      <Arg>-Command</Arg>
      <Arg>(Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average</Arg>
    </Command>
    <Fill output="total"><Regex pattern="(?&lt;load&gt;[\d.]+)" /><Value>load</Value></Fill>
  </Implementation>

  <Implementation os="macos" type="command" interval="2s">
    <Command program="top">
      <Arg>-l</Arg>
      <Arg>2</Arg>
      <Arg>-n</Arg>
      <Arg>0</Arg>
      <Arg>-s</Arg>
      <Arg>1</Arg>
    </Command>
    <Fill output="total">
      <Regex pattern="CPU usage: (?&lt;user&gt;[\d.]+)% user, (?&lt;sys&gt;[\d.]+)% sys" match="last" />
      <Value>user + sys</Value>
    </Fill>
  </Implementation>
</Provider>
```

The Windows implementation reads a CIM property rather than a performance counter, because
counter names are translated on non-English Windows. On macOS the first sample of `top` is an
average since boot, so the second one is used.

**A provider with an implementation per GPU vendor.** GPU load, VRAM and temperature
(the AMD implementation is left out):

```xml
<Provider name="gpu">
  <Output name="load" shape="Metric" unit="%" max="100" />
  <Output name="vram" shape="Metric" unit="MiB" />
  <Output name="temp" shape="Metric" unit="°C" />

  <Implementation type="command" interval="2s" requires="nvidia-smi">
    <Command program="nvidia-smi">
      <Arg>--query-gpu=utilization.gpu,memory.used,memory.total,temperature.gpu</Arg>
      <Arg>--format=csv,noheader,nounits</Arg>
    </Command>
    <Fill output="load"><Csv /><Value>csv[0]</Value></Fill>
    <Fill output="vram"><Csv /><Value>csv[1]</Value><Max>csv[2]</Max></Fill>
    <Fill output="temp"><Csv /><Value>csv[3]</Value></Fill>
  </Implementation>

  <Implementation type="command" interval="2s" requires="rocm-smi">…</Implementation>
</Provider>
```

**A provider with actions.** Docker containers as a Table, with start, stop and restart for a
container and for a whole compose project. A column's `value` reworks what its path found,
read as `it`. On Windows, Docker listens on a named pipe instead of a socket:

```xml
<Provider name="docker">
  <Output name="containers" shape="Table" columns="id,name,project,state,status" />
  <Actions>
    <Action name="start" params="container" />
    <Action name="stop" params="container" destructive="true" />
    <Action name="restart" params="container" destructive="true" />
    <Action name="start-project" params="project" />
    <Action name="stop-project" params="project" destructive="true" />
    <Action name="restart-project" params="project" destructive="true" />
  </Actions>

  <Implementation os="linux,macos" type="http" interval="5s">
    <Http socket="/var/run/docker.sock" />
    <Fill output="containers">
      <Get path="/containers/json?all=true" format="json" />
      <Rows path="$[*]">
        <Column name="id" path="$.Id" />
        <Column name="name" path="$.Names[0]" value="trim(it, '/')" />
        <Column name="project" path="$.Labels['com.docker.compose.project']" />
        <Column name="state" path="$.State" />
        <Column name="status" path="$.Status" />
      </Rows>
    </Fill>
    <Run action="start" method="POST" path="/containers/{container}/start" />
    <Run action="stop" method="POST" path="/containers/{container}/stop" />
    <Run action="restart" method="POST" path="/containers/{container}/restart" />
    <Run action="stop-project" program="docker">
      <Arg>compose</Arg><Arg>-p</Arg><Arg>{project}</Arg><Arg>stop</Arg>
    </Run>
    …start-project and restart-project alike…
  </Implementation>

  <Implementation os="windows" type="http" interval="5s">
    <Http pipe="docker_engine" />
    …the same Fill and Run…
  </Implementation>
</Provider>
```

**A generic list widget with a button per row.** It accepts any Table that has `name` and
`state` columns, and names no provider:

```xml
<Widget name="row-list" accepts="Table" requires="name,state">
  <p:Param name="title" type="text" default="" />
  <p:Param name="rowAction" type="action" />
  <p:Param name="rowActionLabel" type="text" default="Run" />
  <Card>
    <CardHeader>{settings.title}</CardHeader>
    <ListGroup>
      <p:Each in="rows" as="row">
        <ListGroupItem>
          <Badge Color="{row.state == 'running' ? 'Success' : 'Secondary'}">{row.state}</Badge>
          {row.name}
          <p:If test="settings.rowAction">
            <Button Size="Small" OnClick="{settings.rowAction}">{settings.rowActionLabel}</Button>
          </p:If>
        </ListGroupItem>
      </p:Each>
    </ListGroup>
  </Card>
</Widget>
```

**A layout.** The placement, not the widget, says that the row button restarts a container:

```xml
<Layout name="main" columns="24" rows="18" theme="dark" refresh="2s">
  <Placement widget="gauge-with-trend" output="cpu.total" x="0" y="0" w="6" h="5">
    <Setting name="title">CPU</Setting>
  </Placement>
  <Placement widget="gauge-with-trend" output="gpu.load" x="6" y="0" w="6" h="5">
    <Setting name="title">GPU</Setting>
  </Placement>
  <Placement widget="row-list" output="docker.containers" x="12" y="0" w="12" h="18">
    <Setting name="title">Containers</Setting>
    <Setting name="rowAction">docker.restart(container: row.id)</Setting>
    <Setting name="rowActionLabel">Restart</Setting>
  </Placement>
</Layout>
```

**A theme** (`themes/dark.scss`):

```scss
$body-bg: #101418;
$body-color: #d8dee9;
$primary: #5e81ac;
$font-size-base: 1.1rem;

.card { border: none; }
```

**A pack manifest (later):**

```xml
<Pack name="system" version="1.0.0" kit="Blazorify.Bootstrap 1.3">
  <Include path="providers/cpu.xml" />
  <Include path="providers/gpu.xml" />
  <Include path="widgets/gauge-with-trend.xml" />
  <Include path="layouts/main.xml" />
</Pack>
```

## First version

0. **Prove the device can run the Display.** A bare Blazor Server page with one counter that
   updates every second, served on 5090 and opened in the device's WebView over `adb reverse`.
   If the WebView cannot run Blazor's script, the plan changes before anything else is built.
1. **The engine, the system definitions and the Display.**
   - The definition store, the provider host, the expression language, the `file` and `command`
     types, and the Metric shape.
   - Provider definitions with Linux implementations for RAM, CPU and load, GPU load and VRAM
     (`nvidia-smi`), and temperatures (hwmon). Windows and macOS implementations follow.
   - The kit registry and the widget renderer, with one or two Metric widget definitions.
   - A hand-written layout file and a default theme compiled at startup, shown on the Display.
   - Development and checks happen in a desktop browser (Playwright), not on the device.
2. **The Admin.**
   - Set the grid's size; add, remove, move and resize placements; bind them and fill in their
     settings.
   - The layout file is saved and applied to the Display live.
   - Approving definitions that run commands or write actions.
3. **The Docker provider and its widgets.** This step adds the `http` type, the Table shape,
   `p:Group` and actions. In the spirit of Docker Desktop and Portainer, kept minimal:
   - Containers are grouped by compose project; containers without one are grouped as one.
     Each group shows its name and how many of its containers run, such as `15 / 17`.
   - Tapping a group opens it, listing each container with its state and status
     (`Up 7 hours`).
   - Each container can be started, stopped and restarted, and so can a whole project, through
     `docker compose -p <project>`. Stop and restart are destructive.
   - Per-container CPU and memory, and logs, come later.
4. **Running on the PC.**
   - The server is started as a service: a systemd user service on Linux first; a Windows
     service and launchd agent later. The service's tool path is set in the settings.
   - The server watches for devices on adb and runs `adb reverse` for each one as it appears.
     No udev rule is needed.
   - The Admin's device list: name a device, assign it a layout, edit that layout.
5. **The APK** (`android/`, Kotlin, minSdk 23).
   - It is a full-screen WebView and nothing else: screen kept on, immersive mode, registered
     as the HOME app, loading `http://localhost:5090/`.
   - When the server can't be reached, it shows a "waiting for PC" screen and retries.
   - Later, settings of its own, such as dimming the screen and silencing notifications.

## Avoid

- **No network path to the device** other than adb over USB.
- **No logic or state on the device,** and no Blazor WebAssembly.
- **No external calls from the device.** Anything from the internet is fetched by the server.
- **No authentication or authorization.** Porthole is installed on one's own PC; Security says
  what protects it instead.
- **No analytics, telemetry or third-party kiosk software.**

## Later

- **Packs and pack-qualified names** (see Packs).
- **Streaming providers** for Docker's events and container logs, with the Items shape.
- **Live reload of themes.**
- **A generated XSD for widgets,** from the kit registry.
- **Feeds:** RSS or XML feeds and chosen websites, checked by the server and shown as the
  latest items.
- **Window actions on the PC,** such as minimizing or maximizing a window. Wayland limits what
  an app may do to other windows; **open** how.
- **Media:** playing a video, podcast or live stream on the device. The PC has to proxy it,
  because the device is offline. **open** whether this is a widget or a separate mode.
- **The device as an extra monitor,** over adb. This is a separate mode, not a widget. One route
  is a virtual monitor registered with the PC's display server, streamed to a viewer on the
  device. **open**.
- **Stream outputs:** an output that carries an HLS or MJPEG address, and a widget that plays it.
- **Devices on the local network,** such as tablets that adb cannot reach. The Display then
  listens beyond 127.0.0.1, so each device is paired with a code first. **open** how.
- **A mirrored Display for old browsers** that cannot run Blazor Server, such as iOS 5's.
  Headless Chromium on the PC opens the device's layout at its screen size and sends it frames
  when they change; taps come back as positions and are replayed there. Which streaming
  methods such browsers play is to be proven on a device first.
- **CVE alerts** for what actually runs on the PC.
- **Brightness on a schedule,** because the backlight is the main power draw.
- **Several pages** that rotate, or are swiped between, on the device.
- **Sandboxed providers,** before any gallery exists. Someone installing a pack may not be able
  to read what its commands do, so approval alone is not enough.
  - Every `command` provider and every write action runs in a sandbox: Landlock and bubblewrap
    on Linux, an AppContainer on Windows, the sandbox on macOS.
  - By default a sandboxed command sees a read-only system, no home folder and no secrets, and
    has no network.
  - A pack declares the capabilities it needs: paths to read, hosts to reach, sockets such as
    Docker's. Importing it shows them in plain words, and the sandbox grants only those.
  - Packs in a gallery are reviewed and signed.

## Open decisions

None at the moment. New ones are added here as they come up.

## Testing

Each step ships with its tests: proved red, then green. UI steps are checked in Playwright,
including at the device's screen size.
