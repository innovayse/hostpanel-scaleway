# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - Unreleased

### Added

- Scaleway Instances as a Hostpanel virtual server plugin on `Hostpanel.Sdk` 3.19.0 (minimum host 0.12.0): create (keyed on the name and a
  service tag, powered on after the create, an SSH key as the documented `AUTHORIZED_KEY` tag), start, stop, reboot,
  suspend, unsuspend, terminate with the deletion of every volume of the server, plan change through the compatible
  types of the server, power state, plan and image catalogue of the zone, server listing and connection test.
- Capability `virtualServerSshKeyRequired`: a create without a valid SSH key is refused, and every create answer sets
  `VirtualServerInstance.SshKeyOnly`. Needs `Hostpanel.Sdk` 3.19.0 and host 0.12.0.
- Rebuild, root password reset and console sessions answer `NotSupported`, because the Scaleway Instance API has no call
  for them and sets no root password on a Linux server.
