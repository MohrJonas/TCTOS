# TCTOS

TCTOS manages desktop-style application containers on a NixOS host. A root daemon, `tctosd`, drives [Incus](https://linuxcontainers.org/incus/) to create, start, stop, provision, snapshot and delete containers. The command-line client, `tccc`, talks to the daemon over a Unix socket. Containers can be given access to selected host resources (GPU, KVM, Wayland, PipeWire, PulseAudio, X11, YubiKey) through *features*, and outbound network traffic can be restricted with *ACLs*.

The host is configured with the NixOS modules in this repository. Containers can be based on any Incus image. NixOS containers get a special provisioning path (see [Provisioning](#provisioning-and-nixos-containers)).

> **Status:** This documentation describes the code in the working tree. Some parts are untested or have known limitations. They are marked where they occur, and collected in [Known limitations](#known-limitations).

## Contents

- [Overview](#overview)
- [Requirements](#requirements)
- [Installation](#installation)
- [Configuration reference](#configuration-reference)
- [CLI reference](#cli-reference)
- [Features](#features)
- [Network ACLs](#network-acls)
- [Snapshots](#snapshots)
- [Provisioning and NixOS containers](#provisioning-and-nixos-containers)
- [Environment variables](#environment-variables)
- [Troubleshooting](#troubleshooting)
- [Known limitations](#known-limitations)

## Overview

| Component | Project | Role |
|---|---|---|
| `tctosd` | `TCTOS.Daemon` | Root daemon. Owns all container state and talks to Incus. Listens on a Unix socket. |
| `tccc` | `TCTOS.Console` | Command-line client. Sends requests to the daemon socket. |
| `TCTOS.Components.Shutdown` | `TCTOS.Components.Shutdown` | Runs when the daemon stops (optional shutdown hook). |
| `TCTOS.Components.Snapshot` | `TCTOS.Components.Snapshot` | Snapshots all containers (optional timer). |
| `simlog` | `simlog` (Python script) | Runs commands inside containers. Installed as `/sbin/simlog` in each container. |
| Features | `TCTOS.Features.*` | Plugins that expose host resources to containers. |

Data layout under the data root (default `/var/lib/tctos`):

```
/var/lib/tctos/
├── configuration.json   # written by the NixOS module on every daemon start
├── tctos.socket         # daemon socket (group: tctos)
├── simlog               # symlink into the Nix store
├── features/            # one symlink per enabled feature package
├── containers/          # per-container state
└── applications/        # exported desktop applications
```

## Requirements

- **NixOS** with flakes enabled (for the flake installation) or with the modules imported directly.
- **Incus** enabled on the host: `virtualisation.incus.enable = true;`. The TCTOS module asserts this.
- **An Incus storage pool and a bridge that already exist.** TCTOS does not create them. You must name them in `services.tctos.configuration`. (Inferred from the code: no pool or bridge creation was found in the daemon or operations. Verify with `incus storage list` and `incus network list`.)
- **Containers must have systemd and `systemctl`.** This is a hard requirement for every container, regardless of distribution.
- For containers that use ansible provisioning: `python3`, and network access to package mirrors. The NixOS branch of the provisioner also needs network access to the Nix binary caches.

## Installation

### 1. Add the flake input

```nix
# flake.nix of your host
{
  inputs = {
    nixpkgs.url = "github:NixOS/nixpkgs/nixos-26.11";
    tctos.url = "path:/path/to/TCTOS";   # or github:<owner>/TCTOS
  };

  outputs = { self, nixpkgs, tctos, ... }: {
    nixosConfigurations.myhost = nixpkgs.lib.nixosSystem {
      system = "x86_64-linux";
      modules = [
        ./configuration.nix
        tctos.nixosModules.default   # same as nixosModules.tctos
        tctos.nixosModules.console   # optional, installs tccc system-wide
      ];
    };
  };
}
```

The flake exposes:

| Output | Purpose |
|---|---|
| `nixosModules.tctos` (alias `default`) | Daemon service, socket, data directories, shutdown and snapshot units. |
| `nixosModules.console` | Installs `tccc` and related tools system-wide. |
| `packages.<system>.tctos` | The daemon and components. |
| `packages.<system>.tccc` | The CLI. |
| `packages.<system>.default` | Same as `tctos`. |

Supported systems: `x86_64-linux` and `aarch64-linux`.

### 2. Enable Incus and TCTOS

```nix
# configuration.nix
{
  virtualisation.incus.enable = true;

  services.tctos = {
    enable = true;
    configuration = {
      pool = "default";   # existing Incus storage pool
      bridge = "incusbr0"; # existing Incus bridge
    };
  };

  programs.tctos-console.enable = true;

  # Allow a user to use tccc without root
  users.users.alice.extraGroups = [ "tctos" ];
}
```

Rebuild with `nixos-rebuild switch --flake .#myhost`.

### 3. Verify

```sh
systemctl status tctosd
ls -l /var/lib/tctos/tctos.socket     # group should be "tctos"
cat /var/lib/tctos/configuration.json
tccc features
```

Log out and back in after adding yourself to the `tctos` group so the new group membership takes effect.

## Configuration reference

All options live under `services.tctos` (daemon) or `programs.tctos-console` (CLI).

### `services.tctos`

| Option | Type | Default | Description |
|---|---|---|---|
| `enable` | bool | `false` | Enable the daemon. |
| `package` | package | `nix/package.nix` | Builds `tctosd`, `TCTOS.Components.Shutdown` and `TCTOS.Components.Snapshot` (.NET 10). |
| `dataRoot` | path | `/var/lib/tctos` | Root of all TCTOS state. |
| `socketPath` | path | `<dataRoot>/tctos.socket` | Unix socket the daemon listens on. |
| `socketGroup` | string | `tctos` | Group that owns the socket. The module creates this group. |
| `logLevel` | enum | `Information` | One of `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical`, `None`. |
| `configuration.pool` | string | required | Incus storage pool used for new containers. |
| `configuration.bridge` | string | required | Incus network bridge used for new containers. |
| `configuration.nonPersistentRoot` | path | `/run/tctos` | Runtime directory for non-persistent state. |
| `features` | attrs of (path or package), nullable | all repo features | Feature packages to expose. Each entry is symlinked to `<dataRoot>/features/<name>`. Set an entry to `null` to drop it. |
| `extraPackages` | list of packages | `[]` | Extra packages added to the daemon's `PATH`. |
| `shutdownHook.enable` | bool | `true` | Run `tctos-shutdown` (`TCTOS.Components.Shutdown`) when the daemon stops. |
| `snapshotTimer.enable` | bool | `false` | Run `tctos-snapshot` on a timer. |
| `snapshotTimer.onCalendar` | string | `daily` | systemd `OnCalendar` expression for the snapshot timer. The timer is `Persistent = true`. |

Example with a custom log level, a dropped feature and a nightly snapshot:

```nix
services.tctos = {
  enable = true;
  logLevel = "Debug";
  configuration = { pool = "tank"; bridge = "incusbr0"; };
  features = {
    x11-unsafe = null;   # do not expose unsafe X11 at all
  };
  snapshotTimer = {
    enable = true;
    onCalendar = "*-*-* 03:00:00";
  };
};
```

Notes:

- `configuration.json` (keys: `pool`, `bridge`, `nonPersistentRoot`) is written to the data root on **every** daemon start. Change the options in Nix and rebuild, not the file.
- The module removes the old socket before the daemon starts and then chgrps the new socket to `socketGroup`.
- The daemon service runs as root, starts after and requires `incus.service`, uses `KillSignal = SIGINT`, and has `TimeoutStopSec = 5min`.
- The daemon's `PATH` includes ansible, systemd, incus and xwayland-satellite, plus any `extraPackages`.
- The `simlog` symlink, the feature symlinks and the data directories are created with tmpfiles rules.

### `programs.tctos-console`

| Option | Type | Default | Description |
|---|---|---|---|
| `enable` | bool | `false` | Install `tccc` system-wide. |
| `package` | package | `nix/console.nix` | The CLI package. |
| `extraPackages` | list of packages | `[]` | Extra packages on the CLI's `PATH`. |

The module also installs `incus` and `bat` system-wide.

## CLI reference

`tccc` is the client. The root command is `TheContainerControlCenter`, but you invoke it as `tccc`.

### Global options

| Option | Short | Description |
|---|---|---|
| `--verbose` | `-v` | More logging. |
| `--plain` | `-p` | No colors and no spinners. Also skips confirmation prompts (see [Deleting containers](#deleting-containers)). |
| `--socket <path>` | | Daemon socket. Default `/var/lib/tctos/tctos.socket`. |

Run `tccc --help` or `tccc <command> --help` for the full help text.

### Command tree

```
tccc
├── features                              list all features
├── launch <container> <executable> [args...] [--wait]
├── exec <container> <executable> [args...]   interactive, via simlog
├── ct (alias: container)
│   ├── list (ls)
│   ├── create (new) <image> <name> [-d <description>] [-f <feature>]... [-c <color>]
│   ├── start (up) <name>
│   ├── stop (halt, down) <name>
│   ├── delete (rm) <name>
│   ├── shell <name> [--uid N] [--gid N] [--shell <path>]
│   ├── provision (prov)
│   │   ├── run <name>
│   │   ├── edit <name>
│   │   └── show <name>
│   ├── feature
│   │   ├── add <name> <feature>
│   │   ├── remove <name> <feature>
│   │   └── list <name>
│   ├── binary
│   │   ├── list <name>
│   │   └── export <name> <binary_file_path>
│   ├── application
│   │   ├── list <name>
│   │   └── export <name> <desktop_file_path>
│   ├── snapshot (snap)
│   │   ├── create <name> [snapshot_name]
│   │   ├── list <name>
│   │   ├── restore <name> <snapshot_name>
│   │   └── delete <name> <snapshot_name>
│   └── acl
│       ├── attach <name> <acl_name>...
│       └── detach <name> <acl_name>...
└── acl
    ├── add <acl_name> [-d]
    ├── list (ls)
    ├── show <acl_name>
    ├── remove <acl_name>
    └── rule
        ├── add <acl_name> --action allow|deny --to <ip/cidr>
        │         [--protocol tcp|udp] [--port <N or A-B>] [--index <N>]
        └── remove <acl_name> <index>
```

`init` and `events` are not active in this version.

### Container commands

- **`ct create <image> <name>`**: creates the container through the Incus API and starts it. Then provisioning runs (see [Provisioning](#provisioning-and-nixos-containers)). `-c` takes a known color name or `r,g,b`. `-f` may be repeated.
- **`ct start`**: starts a stopped container and runs `simlog true` inside it. Starting an already running container prints "already running" and skips simlog.
- **`ct stop`**: stops the container.
- **`ct shell`**: opens an interactive shell via simlog. `--uid` and `--gid` select the user. `--shell` selects the shell binary.
- **`ct provision run`**: runs provisioning again. The container must be running, otherwise the command fails with "instance not running".
- **`ct provision edit`** and **`ct provision show`**: open or print the provision file.
- **`launch`**: starts a program in the container, detached. With `--wait` the command waits for it to exit. Arguments after the executable are passed to it.
- **`exec`**: runs a program in the container, attached to your terminal (stdin, stdout and stderr). Because it goes through simlog, arguments that start with `-` are rejected. Put such arguments after a value or use `ct shell` instead.

```sh
tccc ct create nixos-26.11 browser -c 200,80,40 -d "Web browsing" -f wayland -f pipewire
tccc ct start browser
tccc ct shell browser --uid 1000 --gid 1000
tccc launch browser firefox-esr https://example.org
tccc ct stop browser
```

### Deleting containers

`ct delete` asks for confirmation before deleting. Pass `--plain` to skip the prompt:

```sh
tccc ct delete old-test          # asks "really delete?"
tccc -p ct delete old-test       # no prompt
```

New containers are created with `security.protection.delete = true`. The daemon clears this flag before deleting, so you do not need to unset it yourself.

## Features

A feature is a plugin that gives a container access to one host resource. Features are symlinked into `<dataRoot>/features/` by the module. List them with `tccc features`.

| Name | Description | Conflicts with |
|---|---|---|
| `gpu` | Passes the host DRI devices into the container. | none |
| `wayland` | Mounts the host Wayland socket. | none |
| `pipewire` | Mounts the host PipeWire socket. | none |
| `pulse` | Mounts the host PulseAudio socket. | none |
| `x11` | Isolated X11 through xwayland-satellite. | `x11-unsafe` |
| `x11-unsafe` | Mounts the host X socket with no isolation. | `x11` |
| `yubikey` | Passes the first YubiKey on the host (smart card and FIDO). | none |
| `kvm` | Passes the host's KVM device (`/dev/kvm`) into the container. | none |

Enable features at create time or later:

```sh
tccc ct create nixos-26.11 dev -f wayland -f gpu
tccc ct feature add dev yubikey
tccc ct feature list dev
tccc ct feature remove dev gpu
```

Notes:

- `x11` and `x11-unsafe` are mutually exclusive. Prefer `x11`. `x11-unsafe` lets the container inject keystrokes into and capture the screen of other host applications. Drop the package entirely with `features.x11-unsafe = null;` if you do not need it.
- The features' `depends` lists are all empty.
- `gpu` and `yubikey` need host permissions that differ per distribution. On NixOS see [Known limitations](#known-limitations).

## Network ACLs

ACLs restrict **outbound** (egress) traffic of a container. An ACL is a named list of ordered rules. Containers can have several ACLs attached.

### Semantics

- **Egress only.** Rules filter traffic leaving the container.
- **Default action is allow.** Traffic that matches no rule is allowed.
- **First match wins.** Rules are evaluated in order. The first matching rule decides the outcome.
- **Protocol.** If `--protocol` is omitted, the rule applies to **all protocols**.
- **Port.** `--port` requires `--protocol`. Use a single port (`443`) or a range (`8000-8999`).
- **Index.** `--index` is 1-based and inserts at that position. Without it, the rule is appended.
- The compiler (`NetworkAclCompiler`) emits only the drop rules it needs.

### Examples

Allow only HTTPS to the Internet and block everything else to a private network:

```sh
tccc acl add web-only -d "HTTPS only"
tccc acl rule add web-only --action deny --to 10.0.0.0/8
tccc acl rule add web-only --action deny --to 192.168.0.0/16
tccc acl rule add web-only --action deny --to 0.0.0.0/0 --protocol tcp --port 1-442
tccc acl rule add web-only --action deny --to 0.0.0.0/0 --protocol tcp --port 444-65535
tccc acl rule add web-only --action deny --to 0.0.0.0/0 --protocol udp
```

Insert an exception before an existing deny:

```sh
tccc acl rule add web-only --action allow --to 10.0.0.5/32 --protocol tcp --port 443 --index 1
```

Inspect, attach and detach:

```sh
tccc acl list
tccc acl show web-only
tccc ct acl attach browser web-only
tccc ct acl detach browser web-only
tccc acl rule remove web-only 3
tccc acl remove web-only
```

`ct acl attach` and `ct acl detach` write the container's NIC configuration right away. `acl rule add` and `acl rule remove` change the ACL itself, and Incus applies that change to every container the ACL is attached to. This is based on reading the code and has not been tested on a live host. Review rules with `acl show` after changing them.

## Snapshots

Snapshots are Incus snapshots of a single container.

```sh
tccc ct snapshot create browser              # name: UTC yyyyMMdd-HHmmss, e.g. 20261225-200001
tccc ct snapshot create browser before-update
tccc ct snapshot list browser
tccc ct snapshot restore browser before-update
tccc ct snapshot delete browser before-update
```

The alias `snap` works for `snapshot`.

### Scheduled snapshots

With `services.tctos.snapshotTimer.enable = true;`, the `tctos-snapshot` oneshot service runs on the schedule in `onCalendar`. It snapshots **all containers**, using one shared timestamp as the name. The timer is `Persistent = true`, so a missed run (for example while the machine was off) runs at the next boot.

## Provisioning and NixOS containers

Provisioning sets up a container after it is created. Provisioning is an Ansible playbook run through the `community.general.incus` connection:

```
ansible-playbook -c community.general.incus -i <container>, -e simlog_path=... /dev/stdin
```

Order of operations during `ct create`:

1. The container is created and started through the Incus API. This does **not** run simlog.
2. Provisioning runs. It installs packages and sets up the user. It also pushes simlog and installs python3.
3. On `ct start`, simlog runs `true` inside the container. This is where simlog first works, because python3 was installed in step 2.

Show or edit the provision file with `tccc ct provision show <name>` or `tccc ct provision edit <name>`. Run it again with `tccc ct provision run <name>` while the container is running.

The default playbook is `GetDefaultProvisionFileTemplate()` in `AnsibleContainerProvisionerImpl`. It detects the OS from `/etc/os-release` and takes one of two branches.

### Requirement: systemd in every container

Every container must have **systemd and `systemctl`**. The NixOS branch enables systemd through the NixOS configuration. Other distributions must ship a systemd-based image.

### NixOS branch (`ID=nixos`)

Provisioning does not install packages one by one. It writes a basic NixOS configuration into the container and calls `nixos-rebuild`:

1. Waits 10 s for package mirrors.
2. Writes `/etc/nixos/flake.nix` in the container.
3. Runs `nixos-rebuild switch --flake /etc/nixos#<host>`.
4. Pushes simlog to `/sbin/simlog` with `incus file push`.

The generated configuration:

- Imports `lxc-container.nix` and uses systemd-networkd with DHCP on `eth0`.
- Creates `/usr/bin/{python3,systemctl,loginctl,dbus-daemon}` and `/bin/bash` through an activation script. `tccc ct shell` relies on `/bin/bash`.
- Installs a desktop set: `firefox-esr`, `thunar`, `mousepad`, `xfce4-taskmanager`, `ristretto`, `parole`, `htop`, `busybox`, `pipewire`, `pulseaudio`, `wayland-utils`, `yubikey-manager`, `xdg-utils`, `xdg-user-dirs`, `shared-mime-info`, and `python3`.
- Enables `hardware.graphics`, `pcscd` and Noto fonts.
- Creates a user named `user` with uid and gid from `TCTOS_UID` and `TCTOS_GID`, in the `wheel` group, with passwordless sudo.

> The generated flake uses **`nixos-unstable`** as its input, not the host's `nixos-26.11`. Packages and options inside a container can therefore differ from the host. See [Known limitations](#known-limitations).

### Other distributions (`debian`, `ubuntu`, `fedora`, `almalinux`/`centos`/`rhel`, `alpine`)

The playbook installs python3, dbus, DejaVu fonts, the utilities listed above (htop, thunar, mousepad, xfce4-taskmanager, ristretto, parole, busybox, firefox), and sudo. It then creates the user and group. An unsupported OS makes the playbook exit with status 1.

## Environment variables

| Variable | Read by | Default | Purpose |
|---|---|---|---|
| `TCTOS_DATA_ROOT` | `tctosd`, `tccc` | `/var/lib/tctos` | Data root. |
| `TCTOS_SOCKET_PATH` | `tctosd` only | `<data root>/tctos.socket` | Socket the daemon creates. |
| `TCTOS_LOGLEVEL` | `tctosd`, `tccc` | `Information` (daemon), `Warning` (`tccc`) | Log level. |
| `TCTOS_UID`, `TCTOS_GID` | provisioning | set per container | UID and GID of the container's `user`. |

**`--socket` and `TCTOS_SOCKET_PATH` are different.** `tccc` takes the socket path only from `--socket` and ignores `TCTOS_SOCKET_PATH`. If you run the daemon with a non-default socket path, pass `--socket <path>` to every `tccc` call, or set an alias.

## Troubleshooting

**`tccc` fails at startup with a missing `configuration.json`.**
`tccc` reads `<data root>/configuration.json` at startup and fails if it is missing. The NixOS module writes it on every daemon start, so start the daemon first: `systemctl start tctosd`. If the file is still missing, check `TCTOS_DATA_ROOT`. It must match the daemon's data root.

**`Permission denied` on the socket.**
The socket is owned by the `tctos` group (or `socketGroup`). Add your user with `users.users.<name>.extraGroups = [ "tctos" ];`, rebuild, then log out and back in. Running `sudo tccc ...` also works.

**`tccc` cannot connect.**
Check `systemctl status tctosd` and `ls -l /var/lib/tctos/tctos.socket`. Check `--socket` if you changed `socketPath`.

**A container is stuck after `ct create`.**
Provisioning takes a while on first run. Check `tccc ct provision show <name>` and the daemon log with `journalctl -u tctosd`. Raise the verbosity with `logLevel = "Debug";` or `tccc -v`.

**`simlog` fails with exit code 127 (`python3: No such file`).**
python3 is installed during provisioning. Run `tccc ct provision run <name>` while the container is running, then `tccc ct start <name>`. If it still fails, the container's OS was not supported by the provisioner.

**`tccc ct provision run` says "instance not running".**
Start the container first.

**`tccc exec` rejects an argument.**
simlog rejects arguments that start with `-`. Use `tccc ct shell` for complex command lines.

**Delete fails with a protection error.**
Containers created by this version have `security.protection.delete = true`. Use `tccc ct delete`, which clears the flag. Do not delete through raw `incus` without clearing it first.

**Incus errors about a missing pool or bridge.**
TCTOS does not create the pool or bridge. Create them in Incus, or correct `configuration.pool` and `configuration.bridge`, then rebuild.

## Known limitations

- **Untested:** GPU access (`gpu`) on NixOS hosts. The render group and device permissions in containers have not been verified.
- **Untested:** YubiKey access (`yubikey`). hidraw permissions on NixOS have not been verified.
- **Version mismatch:** the NixOS provisioning branch uses `nixos-unstable` in the container, while the host uses `nixos-26.11`. Package versions and module options can differ.
- **Pool and bridge:** must already exist in Incus. TCTOS does not create them.
- **ACL application:** the rule model is egress-only and first-match. The compiler emits only needed drops. IPv6 destinations are compiled as a separate family, with `icmp6` for ICMPv6. This is implemented but has not been tested on a live host.
- **`init` and `events`:** not active.
- **Non-NixOS provisioning:** only the distributions listed above are supported.
- **Release test suite:** `TCTOS.Testing.Release` is not part of this documentation and is not yet passing.
