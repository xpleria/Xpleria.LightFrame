# Service smoke harness

`Xpleria.ServiceSmoke` is a LightFrame application hosted the normal way: `ServiceFactory.Run<GenericService<T>>()` on the Generic Host, with `AddSystemd()` and `AddWindowsService()` always registered. It writes one marker line at each lifecycle step:

- `SMOKE: initialized` — `OnInitAsync` ran.
- `SMOKE: shutdown complete` — `OnShutdownAsync` ran to the end (it waits one second first, so a host that did not wait for shutdown would cut it short).
- `SMOKE: process exiting` — the host returned and the process is exiting.

**Status (2026-12-04):**

- **systemd: passed.** Run as a `Type=notify` unit in `jrei/systemd-ubuntu:24.04`: start, `active (running)`, then stop with `Result=success` and exit 0. A build from before `AddSystemd()` timed out on start, so this test detects the old defect.
- **Windows service: passed.** Run under the Windows Service Control Manager (SCM), as LocalSystem, from an elevated shell:
  - `sc start` reached `RUNNING` in 2.4 s, and `sc stop` reached `STOPPED` in 1.5 s with `WIN32_EXIT_CODE 0`.
  - All three markers were written, and the Application log has "Service started/stopped successfully".
  - A build from before `AddWindowsService()` failed to start with error 1053 (SCM events 7009/7000, 30 s connect timeout), so this test detects the old defect.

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

Pass when the service reaches `RUNNING`, stops with `WIN32_EXIT_CODE 0`, and `C:\lf-smoke\smoke-markers.log` holds all three `SMOKE:` lines in order. A Windows service has no console, so the harness also appends each marker to that file next to the executable. Expect "Service started successfully" and "Service stopped successfully" in the Application event log.
