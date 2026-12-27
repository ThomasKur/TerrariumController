<!-- Use this file to provide workspace-specific custom instructions to Copilot. -->

# Terrarium Controller - Development Instructions

## Project Overview
ASP.NET Core Blazor Server application for Raspberry Pi terrarium control. A Raspberry Pico reads the DHT22 sensors and sends readings to the Pi over UART. The app controls a Shelly Power Strip 4 Gen4, persists settings and logs in SQLite, and provides a web dashboard with camera streaming.

## Core Requirements
- Blazor Server web UI with real-time sensor updates via SignalR
- SQLite database for settings and logs with configurable retention (1–24 months, default 12)
- Read temperature and humidity from 1–3 Pico-connected DHT22 sensors over UART
- Control power outlets through a Shelly Power Strip 4 Gen4; do not use local relay GPIO
- Temperature thresholds with 1°C hysteresis for relays 1–3
- Display humidity for every sensor and support independently enabled, configurable out-of-range warnings; humidity never controls a relay
- Daylight scheduler for Relay 4 (configurable on/off times)
- Raspberry Pi Camera Module 3 video feed
- Log history with filterable view; DB size display and compact action
- LAN-only access; no authentication
- Kiosk autostart (Chromium full-screen) on Raspberry Pi OS

## Development Constraints
- Do not add local relay GPIO mappings or PiRelay 6 assumptions
- Preserve 1°C temperature hysteresis for relays 1–3 in code and documentation
- Keep humidity monitoring informational only; allow per-sensor warning enablement and ranges, with no humidity-triggered relay or lockout
- Keep sensor acquisition on the Pico and transfer readings to the Pi over UART
- Treat Shelly outlet assignments as deployment-specific; do not invent a logical-relay-to-outlet mapping
- Assume Raspberry Pi OS environment
- Keep README aligned with implemented behavior
- No secrets or credentials in examples
- Use ASCII-only content unless context already contains non-ASCII

## Tech Stack
- **.NET 10 (`net10.0`, ASP.NET Core)**
- **Blazor Server** for UI
- **SQLite** for persistence
- **UART** for Pico sensor input
- **Shelly Power Strip 4 Gen4** for switched power outlets
- **Raspberry Pi Camera Module 3** for camera input
- **systemd** service unit + **Chromium** kiosk on Raspberry Pi OS

## Directory Structure
```
TerrariumController/
├── README.md
├── LICENSE
├── .github/
│   ├── copilot-instructions.md (this file)
│   └── instructions/
│       └── Instructions.instructions.md
├── 3DPrint/
├── PiSource/
│   ├── TerrariumController.sln
│   ├── src/
│   │   ├── TerrariumController/
│   │   │   ├── TerrariumController.csproj
│   │   │   ├── Program.cs
│   │   │   ├── appsettings.json
│   │   │   ├── Data/
│   │   │   │   ├── AppDbContext.cs
│   │   │   │   ├── Migrations/
│   │   │   │   └── SeedData.cs
│   │   │   ├── Models/
│   │   │   │   ├── SensorReading.cs
│   │   │   │   ├── RelayState.cs
│   │   │   │   ├── LogEntry.cs
│   │   │   │   └── Settings.cs
│   │   │   ├── Services/
│   │   │   │   ├── SensorService.cs (Pico UART input)
│   │   │   │   ├── RelayService.cs (Shelly outlet control)
│   │   │   │   ├── SchedulerService.cs
│   │   │   │   ├── LoggingService.cs
│   │   │   │   ├── CameraService.cs
│   │   │   │   └── SettingsService.cs
│   │   │   ├── Components/
│   │   │   │   ├── Layout/
│   │   │   │   │   └── MainLayout.razor
│   │   │   │   ├── Pages/
│   │   │   │   │   ├── Home.razor
│   │   │   │   │   ├── Settings.razor
│   │   │   │   │   └── LogHistory.razor
│   │   │   │   └── Shared/
│   │   │   │       ├── SensorRow.razor
│   │   │   │       ├── CameraFeed.razor
│   │   │   │       └── DaylightScheduler.razor
│   │   │   ├── wwwroot/
│   │   │   │   ├── css/
│   │   │   │   │   └── site.css
│   │   │   │   └── js/
│   │   │   │       └── site.js
│   │   │   ├── Properties/
│   │   │   │   └── launchSettings.json
│   │   │   └── appsettings.Development.json
│   │   └── ...
│   └── install/
│       ├── setup.sh (Raspberry Pi setup script)
│       ├── terrarium.service (systemd unit)
│       └── kiosk.sh (Chromium kiosk launcher)
├── PicoSource/
│   └── main.py (Pico DHT22 polling and UART output)
└── ...
```

## Implementation Steps (Checklist)

- [ ] Step 1: Create Blazor Server project scaffold
- [ ] Step 2: Design and create SQLite schema (models, migrations)
- [ ] Step 3: Implement core services (Pico UART sensors, Shelly outlets, logging, scheduler)
- [ ] Step 4: Build Blazor components (dashboard layout, settings, log history)
- [ ] Step 5: Wire SignalR for real-time updates
- [ ] Step 6: Integrate Raspberry Pi Camera Module 3 streaming
- [ ] Step 7: Add camera feed embedding and settings
- [ ] Step 8: Test on Raspberry Pi or emulator
- [ ] Step 9: Create setup/install scripts and systemd unit
- [ ] Step 10: Update README with deployment instructions
- [ ] Step 11: Verify build and document any gotchas

## Key Classes/Services to Implement

### Data Models
- `SensorReading`: timestamp, sensor id, temperature, humidity, validity
- `RelayState`: timestamp, relay id, state (on/off), trigger source, sensor values
- `LogEntry`: timestamp, type (relay change/hourly snapshot), details, sensor data
- `Settings`: Shelly outlet assignments, temperature thresholds, per-sensor humidity warning ranges/enabled flags, schedules, retention months, camera params

### Services
- `SensorService`: reads and validates Pico UART sensor frames, broadcasts updates
- `RelayService`: controls Shelly outlets and applies temperature hysteresis
- `SchedulerService`: manages Relay 4 daylight schedule
- `LoggingService`: writes to SQLite, prunes by date, calculates DB size
- `CameraService`: supervises camera streaming and exposes the MJPEG URL
- `SettingsService`: reads/writes SQLite settings, persists UI changes

### Blazor Components
- `Home.razor`: two-row dashboard (sensor readings and thresholds, daylight status, and camera)
- `Settings.razor`: threshold/schedule/retention/camera config
- `LogHistory.razor`: filterable log view with pagination
- `SensorRow.razor`: live T/RH display and saved temperature threshold per sensor
- `CameraFeed.razor`: embedded MJPEG tile
- `DaylightScheduler.razor`: Settings page time picker for Relay 4

## Build & Deployment

**Build:** `pwsh -File PiSource/install/build-for-pi.ps1` from the repository root

**Run locally:** `dotnet run` (requires the .NET 10 SDK and configured hardware integrations)

**Deploy to Pi:** 
1. Copy built artifacts to `/opt/terrarium/`
2. Configure the Pico UART and Shelly Power Strip 4 Gen4 for the installation
3. Copy systemd unit to `/etc/systemd/system/terrarium.service`
4. `sudo systemctl enable --now terrarium`
5. Access at `http://localhost:5000` in Chromium kiosk

## Testing Checklist
- [ ] Pico UART sensor readings update in real time
- [ ] Relay state changes persist to log
- [ ] 1°C hysteresis prevents rapid temperature relay switching
- [ ] Scheduler correctly triggers Relay 4
- [ ] Log retention prunes entries older than configured months
- [ ] DB compact action works and updates size display
- [ ] Camera feed loads and updates in UI
- [ ] Settings persist across restarts
- [ ] Raspberry Pi Camera Module 3 feed loads in the UI

---

**Status:** In progress. Follow the implementation steps sequentially and update this checklist as you progress.
