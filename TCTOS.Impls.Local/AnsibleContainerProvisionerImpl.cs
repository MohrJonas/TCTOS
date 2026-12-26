using Microsoft.Extensions.Logging;
using TCTOS.Abstractions;
using TCTOS.Common;

namespace TCTOS.Impls.Local;

public sealed class AnsibleContainerProvisionerImpl(
    ILogger<AnsibleContainerProvisionerImpl> logger,
    ICommandRunner commandRunner,
    string persistentDataRootPath)
    : IContainerProvisioner
{
    private readonly string _simlogPath = Path.Combine(persistentDataRootPath, "simlog");

    public Task<Result> ProvisionContainer(string containerName, string provisionFileContent,
        Dictionary<string, string> variables)
    {
        return RunCatchingAsync(async () =>
        {
            logger.LogInformation("Provisioning container {ContainerName}", containerName);
            logger.LogDebug("Applying {VariableCount} provisioning variables", variables.Count);
            List<string> args =
            [
                "-c",
                "community.general.incus",
                "-i",
                $"{containerName},"
            ];
            args.Add("-e");
            args.Add($"simlog_path={_simlogPath}");
            foreach (var (key, value) in variables)
            {
                args.Add("-e");
                args.Add($"{key}={value}");
            }

            args.Add("/dev/stdin");

            var result = (await commandRunner.RunCommand("ansible-playbook", args.ToArray(), stdin: provisionFileContent))
                .GetOrThrow();
            if (result.ExitCode != 0)
            {
                logger.LogError(
                    "Provisioning container {ContainerName} failed with exit code {ExitCode}",
                    containerName,
                    result.ExitCode
                );
                throw new Exception($"{result.Stderr}\n{result.Stdout}");
            }

            logger.LogInformation("Provisioned container {ContainerName}", containerName);
        });
    }

    public string GetDefaultProvisionFileTemplate()
    {
        return """
               - name: Container setup
                 hosts: all
                 gather_facts: false
                 tasks:
                   - name: Give package mirrors time to become reachable after container start
                     ansible.builtin.pause:
                       seconds: 10

                   - name: Detect operating system
                     ansible.builtin.raw: |
                       . /etc/os-release
                       echo "$ID $VERSION_ID"
                     register: os_release
                     changed_when: false

                   - name: Provision NixOS container
                     when: os_release.stdout.split()[0] == "nixos"
                     block:
                       - name: Write NixOS configuration
                         ansible.builtin.raw: |
                           cat > /etc/nixos/flake.nix <<'EOF'
                           {
                             inputs.nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";

                             outputs = {nixpkgs, ...}@inputs: {
                               nixosConfigurations."{{ inventory_hostname }}" = nixpkgs.lib.nixosSystem {
                                 modules = [
                                   ({ lib, pkgs, modulesPath, ... }: {
                                     imports = [
                                       "${modulesPath}/virtualisation/lxc-container.nix"
                                     ];

                                     networking = {
                                       dhcpcd.enable = false;
                                       useDHCP = false;
                                       useHostResolvConf = false;
                                       hostName = "{{ inventory_hostname }}";
                                     };

                                     systemd.network = {
                                       enable = true;
                                       networks."50-eth0" = {
                                         matchConfig.Name = "eth0";
                                         networkConfig = {
                                           DHCP = "ipv4";
                                           IPv6AcceptRA = true;
                                         };
                                         linkConfig.RequiredForOnline = "routable";
                                       };
                                     };

                                     services.dbus.enable = true;
                                     system.activationScripts.simlogPath = ''
                                       mkdir -p /usr/bin
                                       ln -sfn ${pkgs.python3}/bin/python3 /usr/bin/python3
                                       ln -sfn ${pkgs.systemd}/bin/systemctl /usr/bin/systemctl
                                       ln -sfn ${pkgs.systemd}/bin/loginctl /usr/bin/loginctl
                                       ln -sfn ${pkgs.dbus}/bin/dbus-daemon /usr/bin/dbus-daemon
                                       mkdir -p /bin
                                       ln -sfn ${pkgs.bash}/bin/bash /bin/bash
                                     '';
                                     environment.systemPackages = with pkgs; [
                                       python3
                                       firefox-esr
                                       htop
                                       thunar
                                       mousepad
                                       xfce4-taskmanager
                                       ristretto
                                       parole
                                       busybox
                                       pipewire
                                       pulseaudio
                                       wayland-utils
                                       yubikey-manager
                                       xdg-utils
                                       xdg-user-dirs
                                       shared-mime-info
                                     ];

                                     hardware.graphics.enable = true;
                                     services.pcscd.enable = true;

                                     fonts.packages = with pkgs; [
                                       noto-fonts
                                       noto-fonts-cjk-sans
                                       noto-fonts-color-emoji
                                     ];

                                     users.groups.users.gid = lib.mkForce {{ TCTOS_GID }};
                                     users.users.user = {
                                       isNormalUser = true;
                                       uid = {{ TCTOS_UID }};
                                       group = "users";
                                       extraGroups = [ "wheel" ];
                                     };

                                     security.sudo.wheelNeedsPassword = false;

                                     nixpkgs.hostPlatform = lib.mkDefault "x86_64-linux";

                                     system.stateVersion = "{{ os_release.stdout.split()[1] }}";
                                   })
                                 ];
                               };
                             };
                           }
                           EOF

                       - name: Rebuild NixOS
                         ansible.builtin.raw: nixos-rebuild switch --flake "/etc/nixos#{{ inventory_hostname }}"

                       - name: Install simlog
                         ansible.builtin.command:
                           argv:
                             - incus
                             - file
                             - push
                             - "{{ simlog_path }}"
                             - "{{ inventory_hostname }}/sbin/simlog"
                             - "--uid"
                             - "0"
                             - "--gid"
                             - "0"
                             - "--mode"
                             - "0544"
                         delegate_to: localhost

                   - name: Finish NixOS provisioning
                     ansible.builtin.meta: end_host
                     when: os_release.stdout.split()[0] == "nixos"

                   - name: Ensure python3 is installed for further Ansible operations
                     ansible.builtin.raw: |
                       if ! command -v python3 >/dev/null 2>&1; then
                         . /etc/os-release
                         case "$ID" in
                           ubuntu|debian)
                             apt-get update -y && apt-get install -y python3
                             ;;
                           fedora)
                             dnf install -y python3
                             ;;
                           almalinux|centos|rhel)
                             yum install -y python3
                             ;;
                           alpine)
                             apk update && apk add python3
                             ;;
                           *)
                             echo "Unsupported OS: $ID"
                             exit 1
                             ;;
                         esac
                       fi
                     changed_when: false

                   - name: Ensure dbus is installed for simlog sessions
                     ansible.builtin.raw: |
                       if ! command -v dbus-daemon >/dev/null 2>&1; then
                         . /etc/os-release
                         case "$ID" in
                           ubuntu|debian)
                             apt-get update -y && apt-get install -y dbus
                             ;;
                           fedora)
                             dnf install -y dbus-daemon
                             ;;
                           almalinux|centos|rhel)
                             yum install -y dbus-daemon
                             ;;
                           alpine)
                             apk update && apk add dbus
                             ;;
                           *)
                             echo "Unsupported OS: $ID"
                             exit 1
                             ;;
                         esac
                       fi
                     changed_when: false

                   - name: Ensure fonts are installed for GUI applications
                     ansible.builtin.raw: |
                       if ! find /usr/share/fonts -type f \( -name '*.ttf' -o -name '*.otf' \) 2>/dev/null | grep -q .; then
                         . /etc/os-release
                         case "$ID" in
                           ubuntu|debian)
                             apt-get update -y && apt-get install -y fonts-dejavu-core
                             ;;
                           fedora)
                             dnf install -y dejavu-sans-fonts
                             ;;
                           almalinux|centos|rhel)
                             yum install -y dejavu-sans-fonts
                             ;;
                           alpine)
                             apk update && apk add font-dejavu
                             ;;
                           *)
                             echo "Unsupported OS: $ID"
                             exit 1
                             ;;
                         esac
                       fi
                     changed_when: false

                   - name: Install basic utilities
                     ansible.builtin.raw: |
                       missing=""
                       for bin in htop thunar mousepad xfce4-taskmanager ristretto parole; do
                         command -v "$bin" >/dev/null 2>&1 || missing="$missing $bin"
                       done
                       if [ -n "$missing" ]; then
                         . /etc/os-release
                         case "$ID" in
                           debian)
                             apt-get update -y && apt-get install -y htop thunar mousepad xfce4-taskmanager ristretto parole busybox firefox-esr
                             ;;
                           ubuntu)
                             apt-get update -y && apt-get install -y htop thunar mousepad xfce4-taskmanager ristretto parole busybox firefox
                             ;;
                           fedora)
                             dnf install -y htop thunar mousepad xfce4-taskmanager ristretto parole busybox firefox
                             ;;
                           almalinux|centos|rhel)
                             yum install -y epel-release
                             yum install -y htop thunar mousepad xfce4-taskmanager ristretto parole busybox firefox
                             ;;
                           alpine)
                             apk update && apk add htop thunar mousepad xfce4-taskmanager ristretto parole busybox firefox
                             ;;
                           *)
                             echo "Unsupported OS: $ID"
                             exit 1
                             ;;
                         esac
                       fi
                     changed_when: false

                   - name: Ensure sudo is installed
                     ansible.builtin.raw: |
                       if ! command -v sudo >/dev/null 2>&1; then
                         . /etc/os-release
                         case "$ID" in
                           ubuntu|debian)
                             apt-get update -y && apt-get install -y sudo
                             ;;
                           fedora)
                             dnf install -y sudo
                             ;;
                           almalinux|centos|rhel)
                             yum install -y sudo
                             ;;
                           alpine)
                             apk update && apk add sudo
                             ;;
                           *)
                             echo "Unsupported OS: $ID"
                             exit 1
                             ;;
                         esac
                       fi
                     changed_when: false

                   - name: Get group with GID
                     command: "getent group {{ TCTOS_GID }}"
                     register: gid_lookup
                     changed_when: false
                     failed_when: false

                   - name: Get group name from GID
                     set_fact:
                       gid_owner: "{{ gid_lookup.stdout.split(':')[0] }}"
                     when: gid_lookup.stdout != ""

                   - name: Remove group
                     ansible.builtin.group:
                       name: "{{ gid_owner }}"
                       state: absent
                     when:
                       - gid_lookup.stdout != ""
                       - gid_owner != "users"

                   - name: Create new group
                     ansible.builtin.group:
                       name: "users"
                       gid: "{{ TCTOS_GID }}"
                       state: present

                   - name: Get user with UID
                     command: "getent passwd {{ TCTOS_UID }}"
                     register: uid_lookup
                     changed_when: false
                     failed_when: false

                   - name: Get username from UID
                     set_fact:
                       uid_owner: "{{ uid_lookup.stdout.split(':')[0] }}"
                     when: uid_lookup.stdout != ""

                   - name: Remove user
                     ansible.builtin.user:
                       name: "{{ uid_owner }}"
                       state: absent
                       remove: true
                     when:
                       - uid_lookup.stdout != ""
                       - uid_owner != "user"

                   - name: Create new user
                     ansible.builtin.user:
                       name: "user"
                       uid: "{{ TCTOS_UID }}"
                       group: "users"
                       state: present
                       create_home: true

                   - name: Allow user to run sudo without password
                     ansible.builtin.copy:
                       dest: "/etc/sudoers.d/user"
                       content: "user ALL=(ALL) NOPASSWD: ALL\n"
                       mode: "0440"
                       owner: root
                       group: root
                       validate: "visudo -cf %s"

                   - name: Install simlog
                     ansible.builtin.copy:
                       src: "{{ simlog_path }}"
                       dest: "/sbin/simlog"
                       mode: "0544"
                       owner: root
                       group: root
               """;
    }
}
