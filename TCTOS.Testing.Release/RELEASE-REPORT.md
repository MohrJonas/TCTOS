# TCTOS Release Report

Status: **NOT RELEASABLE.** Latest run (run 6, non-image tests): `Failed 5, Passed 54, Skipped 0, Total 59`, 3m07s.

Every failing test is either tagged `KnownBug` (a product defect kept red on purpose) or is an open item listed in section 4. Image tests were **not** run in any run in this report cycle, so no image or distro claim is made. Visual and Wayland rendering checks were not performed, so no rendering claim is made.

## 1. Harness

`TCTOS.Testing.Release` is an xUnit project. It runs against the live daemon and real incus containers. It does not mock the daemon or incus.

- **Gate:** the harness refuses to run unless `TCTOS_RELEASE_TESTS=1` is set, so a plain `dotnet test` cannot pass by accident.
- **Data root:** `TCTOS_RELEASE_DATA_ROOT` points at the daemon's data directory (`/tmp/tctos-data` here).
- **Daemon and CLI:** tests talk to the socket (`/tmp/tctos.socket`) through `Infrastructure/DaemonClient.cs`. The CLI is run as a process through `Infrastructure/CliRunner.cs`.
- **Parallelism:** disabled at assembly level (`DisableTestParallelization`), because the tests share one daemon and one incus.
- **Shared container:** `ReleaseFixture` provides one harness-owned container (`NewName("shared")`), provisioned once through `SharedProvisioning`.
- **Assertions:** xUnit `Assert` only. FluentAssertions has been removed from this project.
- **Traits:** `Category=Fast` (no side effects or read-only), `Category=Container` (creates and touches real containers), `Category=Image` (per-distro matrix), `Category=KnownBug` (documents a defect; always runs and fails until the defect is fixed; never skipped).
- **Timeouts:** `Normal` 60 s, `StopStart` 3 min, `Long` 30 min, `Probe` 10 s (`Timeouts.cs`).
- **Full output:** the complete harness output goes to a log file through `ReleaseLog`. The default is next to the test run; `TCTOS_RELEASE_LOG` overrides the path (read in `TestConfig.cs`). `ReleaseLog` is one file per test process.
- **xUnit summary:** xUnit writes its own summary to stdout, not to `ReleaseLog`. To read the result, grep the redirect file for `Failed!`, `Passed!`, or `Failed TCTOS`. The Ansible output in the log is not a summary.

| File | Purpose |
|---|---|
| `CliFastTests` | CLI help, feature list, unknown subcommands, missing socket |
| `DaemonProtocolFastTests` | Protocol: feature list, malformed JSON, unknown discriminator, invalid names, missing containers |
| `ContainerRuntimeTests` | Start/stop via CLI, launch exit codes, `--` passthrough, provisioned tools on PATH, sudo, UID mapping, simlog |
| `ContainerFeatureTests` | Feature add/remove over socket and CLI, GPU device, unknown feature |
| `ContainerProvisionTests` | Provision content round-trip, show, edit, socket sudo setup, CLI run |
| `ApplicationExportTests` | Export lifecycle. Asserts a non-empty listing (see 4.1). |
| `LifecycleTests` | Create, start, stop, delete round-trip |
| `ImageTests` | Image matrix (alma, debian, ubuntu, fedora). **Not run in this report cycle.** |
| `KnownBugTests` | KB01 to KB09 (section 3) |

## 2. Run 6 results

Command:

```
TCTOS_RELEASE_TESTS=1 TCTOS_RELEASE_DATA_ROOT=/tmp/tctos-data dotnet test TCTOS.Testing.Release/TCTOS.Testing.Release.csproj --filter "Category!=Image" --logger "trx;LogFileName=/tmp/release-run6.trx" > /tmp/release-run6.txt 2>&1
```

Output: `/tmp/release-run6.txt`. TRX: `/tmp/release-run6.trx`. Per-class counts were taken from the TRX with a scratch parser (`/tmp/trxparse.py`, outside the repo).

### 2.1 Failing tests (5)

| Test | Symptom | Classification |
|---|---|---|
| `KnownBugTests.KB06_ConflictingFeatures_AreRejected` | `addFeature x11-unsafe` succeeds while `x11` is set. The daemon's conflict list for `x11-unsafe` is `["x11"]`, but the add path does not check it. | Product defect, `KnownBug`, stays red |
| `KnownBugTests.KB07_DuplicateFeature_IsRejectedOrStoredOnce` | Duplicate `gpu` is accepted and stored 2 times | Product defect, `KnownBug`, stays red |
| `KnownBugTests.KB08_CliStart_MissingContainer_WritesErrorToStderr` | Error is not written to stderr (see 3.5) | Product defect, `KnownBug`, stays red |
| `KnownBugTests.KB09_ListExportable_ReturnsDesktopFilePaths` | `Collection: []` (empty listing) | Export defect, `KnownBug`, stays red. Two causes, both measured (see 3.6). |
| `ApplicationExportTests.ApplicationExport_Lifecycle` | `listExportableApps returned an empty listing` | Same symptom as KB09. Not `KnownBug`-tagged. Stays red (see 4.1). |

### 2.2 Passing tests (54)

| Class | Passed | Notes |
|---|---|---|
| `CliFastTests` | 5 | help, feature list, unknown subcommand, missing socket, missing container |
| `ApplicationExportTests` | 0 | 1 test, failed (see 2.1). The run 4 false green is gone. |
| `ContainerFeatureTests` | 8 | add/remove for gpu, pipewire, pulse, wayland, x11, x11-unsafe; unknown feature rejected with config unchanged; `Gpu_CliAddAndRemove` |
| `ContainerProvisionTests` | 5 | content round-trip, show, edit, socket sudo setup, CLI run |
| `ContainerRuntimeTests` | 18 | launch tests (5), provisioned tools on PATH (8: htop, pcmanfm, mousepad, xfce4-taskmanager, ristretto, parole, dbus-daemon, python3), passwordless sudo, host-UID match, simlog executable, start-twice, stop |
| `DaemonProtocolFastTests` | 12 | feature list (names, descriptions, x11-unsafe conflicts), malformed JSON, unknown discriminator, invalid name, unknown feature, missing container for delete/getProvision/start/stop, list returns an array |
| `KnownBugTests` | 5 | KB01, KB02, KB03, KB04, KB05 (all fixed; see section 3) |
| `LifecycleTests` | 1 | `CreateStartStopDelete_RoundTrip`. The Alpine CDN failure from run 4 did not recur (see 4.4). |

Total: 5 + 0 + 8 + 5 + 18 + 12 + 5 + 1 = 54.

### 2.3 Run history

Run 3 counts were not recorded and are not reconstructed here.

| Run | Failed | Passed | Notes |
|---|---|---|---|
| 2 | 14 | 45 | From the earlier version of this report |
| 3 | n/a | n/a | Counts unavailable |
| 4 | 5 | 54 | KB06 to KB09 and `LifecycleTests.CreateStartStopDelete_RoundTrip` (Alpine CDN transient). `ApplicationExport` passed (false green, see 4.1). |
| 5 | 39 | 20 | Caused by a YAML indentation regression in the default template that I introduced. Fixed, and checked with `ansible-playbook --syntax-check`. |
| 5b | 6 | 53 | KB06 to KB09, `ApplicationExport_Lifecycle` (now asserts a non-empty listing), and `ProvisionedTool_IsOnThePath(thunar)`, which is expected because the template now installs pcmanfm |
| 6 | 5 | 54 | KB06 to KB09 and `ApplicationExport_Lifecycle`. The thunar test case was changed to pcmanfm, so it passes. |

### 2.4 Changes since run 4

- **Template (`TCTOS.Impls.Local/AnsibleContainerProvisionerImpl.cs`):**
  - `gather_facts: false` on the default playbook.
  - `ansible.builtin.pause` with `seconds: 10` as the first task (lines 66 to 69). This is the Fedora delay test you asked for. Its effect on Fedora is untested.
  - `pcmanfm` replaces `thunar` on apt, dnf, yum, and apk (lines 146 to 170).
- **Test (`ContainerRuntimeTests.cs` line 39):** `[InlineData("pcmanfm")]` replaces `[InlineData("thunar")]`. This follows the template change and your spec.
- **Test (`ApplicationExportTests`):** now asserts that the listing is non-empty. Before, it only asserted that the call returned without error.
- **Product:** `ListExportableApplicationsHandler.cs` line 40 is `Add` (was `AddRange`, see 3.7). `LocalUnixSocketListener.Dispose()` has a guarded delete (see 3.8).

## 3. Findings and status

### 3.1 KB01, KB02, KB03, KB04, KB05: resolved

- **KB01, KB04, `ListContainers_ReturnsAnArray` (orphan instance):** the orphan `tctos-smoke-alma` (a RUNNING incus instance with no TCTOS configuration) was removed on your approval (decision d). `ListContainers` also skips and logs malformed containers, so one bad instance no longer breaks the whole list.
- **KB02 (shared container missing from list):** passes.
- **KB03 (`UnixSocketWriter` truncated at 4096 bytes):** the writer now reads until EOF (decision c). `ProvisionShow` and `ProvisionEdit` pass as a result.
- **KB05 (`listContainerFeatures` routed to `ListContainersHandler`):** root cause was `ListContainerFeaturesSocketMessage` passing `SocketMessageTypes.ListContainers` to its base constructor. Fixed to `SocketMessageTypes.ListContainerFeatures`. The class-wide silent-reply problem is also fixed: `TCTOS.Daemon/Program.cs` `HandleMessage` now returns an error response when a handler fails instead of `null` (decision i). The KB05 test asserts `gpu` is in the reply, so this is a real pass.

### 3.2 KB06, KB07: open product defects (KnownBug, red)

- **KB06:** `x11-unsafe` conflicts with `x11` are not enforced. The conflict list is present (`["x11"]`), but the add path does not check it.
- **KB07:** duplicate feature names are stored. The fix is either rejection or storing once.

Both stay red as `KnownBug`. Confirmation requested (section 5.2, item v).

### 3.3 F-A: `ct create` provisioning (mostly resolved)

- **Done:** `CreateContainerOperation.WaitForContainerNetworkAsync` polls `/1.0/instances/{name}/state` every 2 s until a global-scope IPv4 address is on eth0. It throws `ContainerNetworkTimeoutException` after 5 minutes (decision a). Provisioning starts only after the wait.
- **Done:** config is written before provisioning (decision f). On provision failure, `RollbackContainerAsync` deletes the container. It never throws, so the original error is what gets reported.
- **Residual:** upstream repository errors (Alpine CDN, see 4.4). The network wait does not cover them.

### 3.4 Fedora (item b): open, not yet tested with the new template

Earlier, `CreateContainerOperation` always used `GetDefaultProvisionFileTemplate()`, so Fedora 43 failed during provisioning and rollback deleted the container before any experiment could run.

The template now installs `pcmanfm` on dnf (lines 146 to 170) and has the 10 s pause at the start. **Neither change has been tried on Fedora.** No `incus launch` of Fedora has been run in this cycle, since that needs your approval (section 5.2, item ii).

Evidence from `/tmp/release-fedora2.log`, from a run made **before** the pcmanfm change (so that run installed Thunar):

- The dnf transaction (347 packages) downloaded completely, including `Thunar-0:4.20.9-1.fc43`.
- Before the failure: `Failed to preset unit: Unit /run/systemd/system/mdmonitor.service is masked` (mdadm). Not investigated further.
- The failing scriptlet is `udisks2-0:2.11.2-1.fc43.x86_64` `%post`: `Non-critical error in %post scriptlet` and `scriptlet failed, exit status 1`. Its output shows `Failed to write 'change' to '/sys/devices/LNXSYSTM:00/uevent'`, and the same for LNXPWRBN, LNXSYBUS and ACPI0010.
- The rpm transaction then fails with `Transaction failed: Rpm transaction failed.`, and the Ansible task returns `rc: 1`.

What this supports: the udisks2 scriptlet fails when it writes `change` to sysfs `uevent` files, and rpm treats that as fatal. The writes are consistent with `udevadm trigger`, but the log never names `udevadm`, so that is an inference. An unprivileged container cannot write those files, which is a plausible container-privilege limit. This is not confirmed.

What this does NOT show:

- That Thunar caused the failure. Thunar downloaded and was not the failing package.
- That pcmanfm avoids the failure. udisks2 may still be pulled in by the file-manager dependency tree. I have not checked that against dnf.
- That the 10 s pause helps. Untested.

The run-4 log has no Fedora error, so it is not evidence for Fedora. Debian and Ubuntu passed in the run 2 era and have not been re-verified since.

### 3.5 Exit codes and stderr (KB08, open)

- `TCTOS.Console/Extensions.cs`: `ExitWithError` writes to **stdout**, not stderr.
- `ExitOnError<TData>` ignores `response.ExitCode`. `ExitOnError(SocketResponse)` uses it.
- `Launch_Cli_PropagatesExitCode` passes, so the launch path does propagate exit codes. Other commands do not.

KB08 stays red. Fixing it means writing errors to stderr and propagating exit codes through every `ExitOnError` path (user Bug E1).

### 3.6 KB09 and the export path: two causes, both measured

Chain: `ListExportableApplicationsHandler` calls `SshFsIncusFileSystem.PrepareFileSystem`. That runs `incus file mount <container>/ <dataRoot>/containers/<name>/mount` as a systemd-run background job (`SystemdBackgroundCommandRunner.RunCommandInBackground`), then sleeps 500 ms (`SshFsIncusFileSystem.cs` line 23). The handler then checks each search path with `DoesDirectoryExistAsync`. It `continue`s on every path, so the listing is empty and the call still succeeds.

**Layer 1: PATH (measured in the run 4 era).** The journal shows `incus: Error: Failed starting sshfs: exec: "sshfs": executable file not found in $PATH`. `systemd-run` reported launch success, so the failure was silent. `sshfs` is now installed at `/run/current-system/sw/bin/sshfs`. The transient unit inherits the systemd manager's PATH, which does not include that directory.

**Layer 2: ownership (measured, probe C).** The unit has no `--uid`, so it runs as root. The FUSE mount is `user_id=0` with no `allow_other`. The daemon runs as `jonas`. As `jonas`, `test -d` exits 1 and `stat` returns `Permission denied`. `Directory.Exists` returns false on EACCES, so an inaccessible mount looks like a missing directory. Probe C reproduced this with `--setenv PATH` set and the unit active.

**Conclusion:** installing sshfs, or fixing PATH alone, does **not** fix KB09. Both layers must be addressed. The earlier wording "sshfs not installed" is stale and is removed.

**Correction to an earlier claim:** `RunCommandInBackground` does check the `systemd-run` exit code (lines 55 to 57). That check only reports that the unit was queued. The runner passes no `--wait`, so it cannot see runtime failures. It would **not** have caught KB09. The existing check is not a fix for this defect.

Other runner issues found while reviewing it (not yet changed):

- The `env` dictionary is passed to `startInfo.Environment`, which is the environment of the `systemd-run` process. It does not reach the unit. Unit environment needs `--setenv`.
- `startInfo.Arguments` is a space-joined string with no quoting.

Probable link: `ApplicationExport_Lifecycle` shows the same empty listing, so it most likely shares both causes. This is an inference and is not verified.

Decision h (export defect and silent mount) is still open. `SystemdBackgroundCommandRunner` and `ListExportableApplicationsHandler` have not been changed for it. KB09 stays red.

Earlier investigation (run 2 era) also observed `systemd-run --unit` and `systemctl stop` timing out for system units as user `jonas`. It has not been re-verified and is not claimed as resolved.

### 3.7 Latent product defects

- **`ListExportableApplicationsHandler.cs` line 40 (`AddRange` defect): resolved.** It is now `exportableApps.Add(filePath);`. The old call bound to .NET 10's `CollectionExtensions.AddRange<T>(params ReadOnlySpan<T>)`, which added each character of the path as a separate entry. It was hidden while the listing was empty.
- **Same handler, `finally` block: open.** `(await incusFileSystem.DisposeFileSystem(...)).ThrowIfFailed()` runs in `finally`. If disposal fails, its exception replaces a successful listing. Change needs approval (section 5.2, item vi).

### 3.8 F-D: `LocalUnixSocketListener.Dispose()`: guarded delete applied

`TCTOS.Impls.Local/LocalUnixSocketListener.cs` `Dispose()` (lines 110 to 111) now runs `if (File.Exists(socketPath)) File.Delete(socketPath);`. Your item 7 approved this.

- Earlier isolated probe: `File.Delete` of a missing file with the directory present does not throw. `File.Delete` after the directory was removed throws `DirectoryNotFoundException`. The guard prevents the second case when the file is already gone.
- The guard has no try/catch. If the directory disappears between the check and the delete, it still throws.
- Stale-socket deletion before bind is already guarded (`ListenAsync`, lines 22 to 25).
- **Not exercised by a test.** The fix is applied but has no test coverage yet.

### 3.9 `Result` and `Result<T>`: stack traces preserved

`TCTOS.Common/Result.cs` rethrows with `ExceptionDispatchInfo.Capture(...).Throw()` in `ThrowIfFailed` (lines 18 to 19) and `GetOrThrow` (lines 29 to 30). The original stack trace is preserved. No dedicated test covers this.

### 3.10 Informational

- `ct feature add` on a stopped container only persists the config. The device appears on the next start. This is intended design, not a defect.
- `ApplicationExportHandler` log message is copied from another handler (cosmetic).
- `Incus.StatesAsync` uses `-c ns` (cosmetic, noted for later).

## 4. Residual issues and test-strength findings

### 4.1 `ApplicationExport_Lifecycle`: now red, correctly, but not tagged

The test asserts that `listExportableApps` returns a non-empty listing. Run 4 had only asserted that the call returned without error, which was a false green. The new assertion fails with `listExportableApps returned an empty listing`. That is the KB09 symptom (3.6). The test is **not** tagged `KnownBug`. Decision requested: section 5.2, item i.

### 4.2 Fedora (item b)

See 3.4.

### 4.3 KB09 (export path)

See 3.6.

### 4.4 Alpine CDN transient

Run 4: `ct create alpine/3.21` failed when `apk update` returned "2 unavailable" on `dl-cdn.alpinelinux.org` ("temporary error"). The network wait (3.3) does not cover this, because the interface already has an address. It did **not** recur in run 6, so `LifecycleTests.CreateStartStopDelete_RoundTrip` passed. It is an upstream transient, not a TCTOS logic bug. No retry has been added (standing rule: no retries without approval). Decision requested: section 5.2, item iv.

### 4.5 Image matrix: not run

`Category=Image` (alma, debian, ubuntu, fedora) was excluded from runs 4 to 6. Fedora is known to fail in provisioning (3.4). The other distros have not been validated in this report cycle.

### 4.6 Visual and Wayland checks: not performed

No rendering claim is made. A container GUI app appearing on screen has not been verified in this cycle. The X11 and Wayland features are covered only by the protocol and config tests in section 2.2.

### 4.7 Harness output

- Full output goes to the `ReleaseLog` file (decision j). `TCTOS_RELEASE_LOG` overrides the path.
- `Check.Shorten()` cut long stderr at 800 characters. That was replaced by full output in the log file (decision j).
- Known-bug tests are never skipped. A fix shows up as a test turning green.

### 4.8 Recent product changes: test coverage (not yet run)

The release project builds with 0 errors and 0 warnings. None of the tests below have run against the live daemon yet. The counts in sections 2 and 6 are from run 6 and do not include them.

| Change | Coverage |
|---|---|
| `ct create` sets `security.protection.delete=true` | `LifecycleTests.CreateStartStopDelete_RoundTrip` asserts the key is `true` after create |
| `DeleteContainersHandler` clears protection when stopped, then deletes | Round trip deletes with `--plain`. `CleanupAsync` deletes through the daemon |
| `ct delete` asks for confirmation (Spectre `Confirm`, default no) unless `--plain` | `LifecycleTests.Delete_WithoutPlain_KeepsContainerWhenNotConfirmed`. The exit code is not asserted, because the harness closes stdin and the prompt gets EOF |
| ACL CLI: `add`, `list`, `show`, `remove`, `rule add`, `rule remove` | `AclFastTests` (3 tests, each removes its ACL in `finally`) |
| Rule without protocol is shown as `all` | `AclFastTests.RuleWithoutProtocol_ShowsProtocolAll` |
| Unknown `--action` is rejected | `AclFastTests.RuleAdd_WithUnknownAction_Fails` |
| simlog symlinked from the store (`nix/module.nix`, `L+` tmpfiles rule) | Not covered by the release tests |
| Flake (`flake.nix`, `flake.lock`) | Not covered. `nix flake show` only |

Resolved:

- **ACL action name.** The CLI and the tests keep `allow` and `deny`. No rename to `drop` (5.2, item vii).
- **Group without subcommand.** `tccc acl` (and every other group) shows the help page. `Required command was not provided.` is not printed. Checked by hand against the built `tccc`. `CliFastTests.GroupWithoutSubcommand_ShowsHelp` covers it, but it has not been run yet (5.2, item viii). `CliFastTests.UnknownSubcommand_FailsWithAMessage` is unchanged. It asserts only failure and non-empty output.

Open:

- **`instances/` prefix.** Not changed. It is used by the Incus REST routes (5.2, item ix).

## 5. Decisions

### 5.1 Decision status (a to j)

| Item | Topic | Status |
|---|---|---|
| a | F-A: wait for container network | Done (2 s poll, 5 min timeout, `ContainerNetworkTimeoutException`). Residual: Alpine CDN (4.4). |
| b | Fedora Thunar / pcmanfm | **Template changed to pcmanfm** (`AnsibleContainerProvisionerImpl.cs` lines 146 to 170). Test updated. **Fedora not tried; effect unknown** (3.4). |
| c | Socket read to EOF | Done. KB03 fixed. |
| d | Orphan `tctos-smoke-alma` | Done. Removed. Malformed containers are skipped and logged. |
| e | FluentAssertions | Done. Removed. |
| f | `ct create` partial write | Done. Config written before provision. Rollback deletes the container on failure and never throws. |
| g | GPU test | Resolved. Passed 4/4, no code change. Caveat: `incus config device list` reads config devices, not live runtime devices. Run 1 failure has not recurred. |
| h | Export defect and silent mount | **Open.** Root cause now measured in two layers (3.6). No handler or runner change yet. Decision needed (5.2, item iii). |
| i | KB05 base ctor and `HandleMessage` error response | Done. Both in source and covered by the KB05 test. |
| j | Full harness output | Done. Written to the log file through `ReleaseLog`. |

Second list (items 1 to 8 from your last message; there was no item 6):

| Item | Topic | Status |
|---|---|---|
| 1 | Try pcmanfm instead of thunar | Done in the template and the test (see b). |
| 2 | Fedora pcmanfm | **Untested.** Needs the Fedora approval (5.2, item ii). |
| 3 | sshfs installed | Done. It is installed, but this alone does not fix KB09 (3.6). |
| 4 | Delay at playbook start | Done: `ansible.builtin.pause`, 10 s. Fedora effect untested. |
| 5 | Check `systemd-run` exit code in `RunCommandInBackground` | The exit check exists (lines 55 to 57). It does **not** detect runtime failures without `--wait`, so it would not have caught KB09. |
| 7 | Guarded delete in `LocalUnixSocketListener.Dispose()` | Done (3.8). Not covered by a test. |
| 8 | Fix `AddRange(string)` | Done. Now `Add` (3.7). |

Also done: `ExceptionDispatchInfo` in `Result` and `Result<T>` (3.9). Item i (`HandleMessage` returns an error on failure) is done (3.1).

### 5.2 Questions for you

i. **`ApplicationExport_Lifecycle`:** it is red and correct, but not tagged. Its failure is the KB09 symptom. (a) Tag it `KnownBug`, which matches the rule that red tests documenting a defect are tagged. (b) Leave it untagged. I recommend (a).

ii. **Fedora (item b / item 2):** (a) accept that Fedora is untested and record it as an open risk; or (b) approve a harness-named container, `incus launch images:fedora/43 tctos-rt-fedora-base`, extract the template to `/tmp/tctos-data`, run `ct prov run`, and delete `tctos-rt-*` afterwards. Option (b) needs your approval. Nothing has been launched yet.

iii. **KB09 fix (decision h).** Both measured layers need changes:
   - (a) Run the unit as the daemon user: `systemd-run --uid=<daemon uid>`. This addresses layer 2.
   - (b) Pass PATH to the unit with `--setenv=PATH=<daemon PATH>`. Prefer the daemon's own PATH to a hardcoded path. This addresses layer 1.
   - (c) Poll for mount readiness with a timeout (for example `stat` in a loop) instead of `Task.Delay(500)` at `SshFsIncusFileSystem.cs` line 23. This removes the race.
   - (d) Return an error when a search path is unreachable, instead of skipping it silently. This changes KB09 from an empty listing to an error. It is a behaviour change and needs its own decision.
   - Also decide: route the `env` dictionary through `--setenv` so it reaches the unit, and quote `startInfo.Arguments`.
   - My recommendation: (a) and (b) together, since they fix the two measured causes. Add (c). Decide (d) separately.

iv. **Alpine CDN transient:** it did not recur in run 6. (a) Tag `LifecycleTests.CreateStartStopDelete_RoundTrip` as `KnownBug`; (b) add a playbook-side retry for `apk update`, which needs approval; or (c) accept it as a transient. I recommend (c), since it did not recur.

v. **KB06, KB07, KB08:** confirm these stay red as `KnownBug` until fixed.

vi. **`finally` throw in `ListExportableApplicationsHandler`:** change it so a disposal failure is logged rather than replacing a successful listing? This changes handler behaviour, so it needs your approval.

vii. **ACL action name: answered.** Keep `allow` and `deny`. No rename to `drop`.

viii. **Group without subcommand: answered.** Option (a): `tccc acl` shows the help page, and `Required command was not provided.` is not shown in the terminal. Internal logging may keep it. Implemented and checked by hand. `CliFastTests.GroupWithoutSubcommand_ShowsHelp` covers it, but has not been run.

ix. **`instances/` prefix (19 case-insensitive matches):** these are Incus REST routes (`/1.0/instances/...` in `TCTOS.Impls.Local/LocalUnixSocketIncusClient.cs`), the `NetworkAclOperation.ToUsedBy` parser, and comments. No TCTOS data path uses `instances`. Removing it from the Incus routes would break the API calls. (a) Remove it only from the parser and comments. (b) Leave everything as is.

## 6. Environment

- NixOS, incus 7.0.2, .NET 10 SDK 10.0.404. User `jonas`.
- Bridge `incusbr0`, 10.187.33.1/24. `/dev/dri` present.
- `sshfs` at `/run/current-system/sw/bin/sshfs`. `fusermount3` at `/run/wrappers/bin/fusermount3`.
- Daemon: PID 125397 (`dotnet TCTOS.Daemon/bin/Debug/net10.0/tctosd.dll`), started by this agent with `TCTOS_DATA_ROOT=/tmp/tctos-data TCTOS_SOCKET_PATH=/tmp/tctos.socket`. Log `/tmp/tctosd.log`. Socket `/tmp/tctos.socket`.
- ImageSharp is pinned at 3.1.12 (license limit). The NU1902 and NU1903 warnings are expected.
- No harness `tctos-rt-*` container exists. Other containers (`tctos-smoke-*`, `tctos-gpu*`, `tctos-pipewire*`, `tctos-pulse*`, `tctos-wayland*`, `tctos-x11*`, `tctos-auto-1`, `tctos-smoke-x11`) are not deleted by the harness.

## 7. Reproduce

```
# daemon (only if down; do not kill a daemon this agent did not start)
TCTOS_DATA_ROOT=/tmp/tctos-data TCTOS_SOCKET_PATH=/tmp/tctos.socket \
  setsid nohup dotnet TCTOS.Daemon/bin/Debug/net10.0/tctosd.dll > /tmp/tctosd.log 2>&1 < /dev/null &

# non-image release run
TCTOS_RELEASE_TESTS=1 TCTOS_RELEASE_DATA_ROOT=/tmp/tctos-data \
  dotnet test TCTOS.Testing.Release/TCTOS.Testing.Release.csproj --filter "Category!=Image" \
  --logger "trx;LogFileName=/tmp/release-run6.trx" > /tmp/release-run6.txt 2>&1

# check the result (xunit summary is in the redirect file, not the ReleaseLog)
grep -n "Failed!\|Passed!\|Failed TCTOS" /tmp/release-run6.txt

# per-class counts from the TRX (scratch script, outside the repo)
python3 /tmp/trxparse.py /tmp/release-run6.trx
```
