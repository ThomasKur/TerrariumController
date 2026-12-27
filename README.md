# Terrarium Controller

Raspberry Pi project that controls lighting and heating devices in a terrarium. The Pico reads 1–3 DHT22 temperature/humidity sensors and sends readings to the Raspberry Pi over UART. The app uses temperature readings to control Shelly Power Strip 4 Gen4 outlets for relays 1–3 when temperatures fall below user-defined thresholds (default 29°C). Sensor names are configurable and default to "Nest 1", "Nest 2", and "Arena". A 1°C hysteresis reduces rapid on/off switching. Relay 4 provides a configurable daylight schedule. Humidity is displayed for all sensors and can produce an out-of-range warning per sensor; humidity does not control any relay.

The control panel presents two rows of controls:

- Row 1: per-sensor live temperature, humidity, relay state, and the saved temperature threshold. Configure thresholds on the Settings page. Enabled humidity warnings appear when the reading is outside that sensor's configured range.
- Navigation: daylight status (sun when Relay 4 is on, moon when it is off). Configure daylight on/off times on the Settings page.
- Row 2: a chart of hourly temperature snapshots from the last 72 hours and a live camera feed. Missing readings leave gaps in the chart. The preview fills its frame and may crop the image edges; select it for the full camera view with digital zoom and scrolling.

## Logging

Logging records all relay state changes with the sensor values that triggered them. As well as hourly log entries with all sensor values. A single log function is responsible for writing the log entries to the SQLite database. Log entries older than the configured retention period (1–24 months, default 12 months) are automatically deleted. The application provides a settings page to adjust the retention period and view the current database size with a compact action.

## Setup

Initial setup configures the application to run on a Raspberry Pi with Pico UART input, Shelly outlet control, and camera support. Optional kiosk mode auto-starts the app in full-screen Chromium. The camera uses Raspberry Pi Camera Module 3 with the installed camera streaming service. See [Deployment](#deployment) below.

Camera compatibility note: the current `terrarium-camera` service is known to run reliably on Raspberry Pi 3 class hardware, while Raspberry Pi 5 deployments can show intermittent startup/stream stability issues depending on camera stack and firmware state.

The default camera URL is `http://localhost:8080`. When the dashboard is opened from another device, the browser uses the dashboard's hostname instead of `localhost`. The camera service serves MJPEG to multiple viewers. Custom non-loopback camera URLs are used unchanged.

## Required Parts

* 1 x Raspberry Pi (5 or later recommended)
* 1 x Raspberry Pi Touch Screen (or use browser access)
* 1 x Shelly Power Strip 4 Gen4
* 3 x [SEN-DHT22](https://www.bastelgarage.ch/dht22-temperature-and-humidity-sensor) connected to the Raspberry Pico
* 1 x [Original Raspberry Pi Camera Module 3](https://www.pi-shop.ch/raspberry-pi-camera-3-wide-noir)

The Raspberry Pi does not drive local relay GPIO. Power switching is provided by the Shelly strip. It has four outlets; configure outlet assignments for the installation without assuming the old PiRelay 6 GPIO mapping.

## Pico UART Sensor Wiring

The Pico is deployed with the sensor polling source code. It reads the DHT22 sensors and sends newline-delimited JSON sensor frames to the Raspberry Pi over UART at 115200 baud. The Raspberry Pi does not read the DHT22 sensors directly.

- Pico `GP0` TX -> Raspberry Pi UART RX, physical pin 10 (`GPIO15`, `/dev/serial0`)
- Pico `GND` -> Raspberry Pi `GND`
- Keep the Pico UART at `3.3V` logic only; do not use `5V` serial adapters on Pi GPIO
- The deployed Pico source is [PicoSource/main.py](PicoSource/main.py). It uses UART0 at `115200` baud and briefly flashes the onboard LED after each successful sensor read.

Before deploying, make sure Raspberry Pi OS exposes the UART on `/dev/serial0` and disables the login shell on that serial port.

## Technology Stack

- **Backend**: ASP.NET Core Blazor Server targeting `net10.0`
- **Database**: SQLite (local file in install directory)
- **Sensor Input**: JSON sensor frames over UART from the Pico
- **Power Control**: Shelly Power Strip 4 Gen4
- **Camera**: Raspberry Pi Camera Module 3 with MJPEG streaming
- **Frontend**: Blazor Server (real-time updates via SignalR)
- **Hardware Integration**: Keep sensor UART and Shelly outlet interactions asynchronous so they do not block the UI.

## Development

See [PiSource](PiSource) for development setup, build and instructions for the App on the Raspberry Pi.

See [PicoSource](PicoSource) for development setup, build and instructions for the App on the Raspberry Pico. (No changes should be required, the sensor reads work.)

## Deployment

### Prerequisites
- Raspberry Pi running Raspberry Pi OS (Trixie)
- Network access for initial setup
- SD card with at least 4GB free space

### Installation Steps

1. **Build the Pi package** on a computer with the .NET 10 SDK:
   ```powershell
   pwsh -File PiSource/install/build-for-pi.ps1
   ```
   This creates `dist/terrarium-pi/` and `dist/terrarium-pi.zip`. The package is self-contained for 64-bit Raspberry Pi OS and includes the application and installer scripts.

2. **Copy the package folder** (or the ZIP archive) to the Raspberry Pi. If copied as a ZIP, extract it first so the `terrarium-pi` folder is available.

3. **Install everything** from the copied folder:
   ```bash
   cd terrarium-pi
   sudo bash setup.sh
   ```
   The installer installs the camera dependencies, creates the dedicated `terrarium` service user, installs the application and camera services, and starts them. A separate .NET runtime installation is not needed.

4. **Verify it's running**:
   ```bash
   sudo systemctl status terrarium
   sudo journalctl -u terrarium -f  # View logs
   ```

4. **Access the UI**:
   - **With Chromium kiosk** (if installed): Touch screen auto-launches full-screen Chromium at startup
   - **Any browser**: Open browser and navigate to `http://<pi-ip>:5000`
   - **Remote SSH**: App runs on port 5000; access from any browser on your network

### Configuration

Application settings are stored in SQLite and managed via the web UI:
- **Thresholds**: Temperature thresholds for Relays 1-3 (default 29°C), adjustable on the Settings page
- **Sensor names**: Set an individual name for each sensor on the Settings page
- **Humidity warnings**: Enable or disable warnings independently per sensor and configure each sensor's minimum/maximum range (default 50-70%; enabled by default for Sensor 1 only). Humidity never triggers a relay.
- **Schedules**: Daylight on/off times for Relay 4
- **Shelly Outlets**: Configure outlet assignments for the installation; the strip has four outlets and does not use Raspberry Pi GPIO mappings
- **Camera URL**: Configured on the Settings page. Camera resolution and frame rate are configured separately in the camera service, not in the web UI.
- **Pico UART Sensor Input**: The installer writes these defaults:
   - `PicoUart__Enabled=true`
   - `PicoUart__Port=/dev/serial0`
   - `PicoUart__BaudRate=115200`
   - `PicoUart__ReadTimeoutSeconds=1.0`
   - `PicoUart__StaleAfterSeconds=20`
- **Log Retention**: Delete entries older than N months (1-24, default 12)

The camera service requests 2304 x 1296 at 20 FPS by default. This increases CPU and network load compared with 1920 x 1080 at 15 FPS; the achievable frame rate depends on the Pi and camera. To change it, run `sudo systemctl edit terrarium-camera` and add a service override, for example:

```ini
[Service]
Environment=CAMERA_WIDTH=1920
Environment=CAMERA_HEIGHT=1080
Environment=CAMERA_FPS=15
```

Save the override and run `sudo systemctl restart terrarium-camera`. Overrides remain in effect after reinstalling the package.

### Log Access

- View logs in the web UI under **Log History** page
- Logs are stored in SQLite and include:
  - Relay state changes with trigger source and sensor values
  - Hourly sensor reading snapshots
  - Automatic pruning by age

### Troubleshooting

If the camera feed cannot connect, check that the camera service is running and listening on port 8080 on the Pi:

```bash
sudo systemctl status terrarium-camera --no-pager
sudo journalctl -u terrarium-camera -n 100 --no-pager
sudo ss -ltnp | grep ':8080'
```

If accessing the dashboard from another device, ensure that device can reach the Pi on port 8080.

## API / Endpoints


## Contributing

When making changes, please follow:
- Keep documentation concise and in present tense
- Do not add local relay GPIO mappings; power switching uses the Shelly Power Strip 4 Gen4
- Preserve the 1°C temperature hysteresis
- Test on actual Raspberry Pi hardware if possible
- Avoid adding secrets or credentials to code examples

For detailed implementation status and remaining tasks, see [IMPLEMENTATION_STATUS.md](IMPLEMENTATION_STATUS.md).

