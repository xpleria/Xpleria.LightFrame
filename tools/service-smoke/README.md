# Service smoke harness

`Xpleria.ServiceSmoke` is a LightFrame application hosted the normal way: `ServiceFactory.Run<GenericService<T>>()` on the Generic Host, with `AddSystemd()` and `AddWindowsService()` always registered. It writes one marker line at each lifecycle step:

- `SMOKE: initialized` — `OnInitAsync` ran.
- `SMOKE: shutdown complete` — `OnShutdownAsync` ran to the end (it waits one second first, so a host that did not wait for shutdown would cut it short).
- `SMOKE: process exiting` — the host returned and the process is exiting.

**Status (2026-12-04): built, not yet run under a service manager.** Running it needs either an elevated shell (Windows service) or a privileged systemd container (systemd), and neither was authorized during the Stage 1–3 run. Until the procedures below pass, real Windows-service and systemd installs remain **unverified**. The 05-Hosting gate lists them as unchecked.

## systemd (Docker, any OS)

Linux, or Docker Desktop with a Linux engine:

```bash
dotnet publish tools/service-smoke/Xpleria.ServiceSmoke -c Release -r linux-x64 --self-contained -o ./.smoke/linux
docker run -d --name lf-smoke --privileged --cgroupns=host -v /sys/fs/cgroup:/sys/fs/cgroup:rw jrei/systemd-ubuntu:24.04
docker cp ./.smoke/linux lf-smoke:/opt/lf-smoke
docker exec lf-smoke sh -c 'cat > /etc/systemd/system/lf-smoke.service <<EOF
[Unit]
Description=LightFrame service smoke
[Service]
Type=notify
ExecStart=/opt/lf-smoke/xpleria-service-smoke
WorkingDirectory=/opt/lf-smoke
TimeoutStartSec=30
[Install]
WantedBy=multi-user.target
EOF
systemctl daemon-reload'
docker exec lf-smoke systemctl start lf-smoke      # returns only after READY=1 (Type=notify)
docker exec lf-smoke systemctl show -p ActiveState lf-smoke
docker exec lf-smoke systemctl stop lf-smoke
docker exec lf-smoke systemctl show -p ExecMainStatus -p Result lf-smoke
docker exec lf-smoke journalctl -u lf-smoke --no-pager | grep SMOKE
docker rm -f lf-smoke
```

Pass when:

1. `systemctl start` returns and `ActiveState=active`. With `Type=notify`, this proves that `AddSystemd()` sent `READY=1`.
2. After the stop, `ExecMainStatus=0` and `Result=success`.
3. The journal shows all three `SMOKE:` lines, in order.

## Windows service (elevated PowerShell)

```powershell
dotnet publish tools/service-smoke/Xpleria.ServiceSmoke -c Release -r win-x64 --self-contained -o C:\lf-smoke
sc.exe create LfSmoke binPath= "C:\lf-smoke\xpleria-service-smoke.exe" start= demand
sc.exe start LfSmoke
sc.exe query LfSmoke            # STATE: RUNNING
sc.exe stop LfSmoke
sc.exe query LfSmoke            # STATE: STOPPED, WIN32_EXIT_CODE: 0
Get-WinEvent -LogName Application -MaxEvents 50 | Where-Object Message -like '*SMOKE*' | Format-List TimeCreated, Message
sc.exe delete LfSmoke
```

Pass when the service reaches `RUNNING` and stops with exit code 0. Under a Windows service, console output is not captured. `AddWindowsService()` sends logs to the Application event log, so check the framework's start and stop log entries there. If the `SMOKE:` lines are needed, temporarily redirect `Console.Out` to a file in the harness.
