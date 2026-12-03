# Hostpanel Scaleway plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A virtual server plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that runs servers on Scaleway Instances.
It is owned and published by Innovayse. It is an external plugin: a separate .NET class library that references only the
published `Hostpanel.Sdk` package and implements `IVirtualServerPlugin` and `IVirtualServerListPlugin`.

- Plugin id: `scaleway`, type `Provisioning`, capabilities `virtualServer`, `virtualServerList` and `virtualServerSshKeyRequired`, server module
  `scaleway`, manifest version 2.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`. Minimum host 0.12.0.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

> **Tested against a real Scaleway account: no.** Every behaviour below is covered by unit tests against a fake API
> written from the Scaleway Instance API reference (the official API documentation and the official Go SDK, which is
> generated from the same API definition). The points under "Assumptions to verify against a real account" must be
> checked before the first production use.

## What it does

One plugin instance serves every Scaleway project. The host sends the server record with each call and the plugin keeps
no state between calls except what it stores per server in the host's plugin store (see below). The provisioning
reference of a virtual server is its zone and its id, `fr-par-1/<uuid>`, so a server created before a change of the zone
setting is still found. A plan is a Scaleway Instance type (`commercial_type`, for example `DEV1-S`), an image is the id
of a public image of the zone (a UUID).

| Host operation | Scaleway call | Notes |
|---|---|---|
| Create | `GET /instance/v1/zones/{zone}/servers?project=&name=`, `GET .../products/servers`, `GET .../products/servers/availability`, `GET .../images/{id}`, `POST .../servers`, `POST .../servers/{id}/action` (`poweron`) | Keyed on the name and a tag. The plugin tags the server `hostpanel-service-<service id>`. A server that holds the name and carries the tag of the same service is the earlier attempt (`AlreadyApplied` with its reference; a stopped one is powered on first); a server that holds the name without that tag makes the name `NameInvalid`. The type must be offered by the zone, not at its end of service and not in `shortage` (`PackageUnknown`); the image must exist, be `available` and match the architecture of the type (`ImageUnknown`). Scaleway creates a server powered off, so the plugin powers it on and waits until it runs, then answers the public IPv4 address. A public IPv4 address is requested with `dynamic_ip_required`. |
| Start, stop | `POST .../servers/{id}/action` (`poweron`, `poweroff`) | The state is read first; a server already in the wanted state is `AlreadyApplied` (`stopped in place` counts as off). The plugin waits until the platform shows the state. A server that is `starting`, `stopping` or `locked` makes the call throw so the host retries. |
| Reboot | `POST .../servers/{id}/action` (`reboot`) | Not waited for. A server that is off is refused (`Other`). |
| Suspend, unsuspend | plugin store, `poweroff` | Suspend sets the suspended mark first, then powers the server off. Start, reboot and plan change are refused with `AccessDenied` while the mark is set. Unsuspend clears the mark and does not power the server on. |
| Terminate | `poweroff`, `DELETE .../servers/{id}`, `DELETE /instance/v1/zones/{zone}/volumes/{id}`, `DELETE /block/v1/zones/{zone}/volumes/{id}` | Scaleway deletes only a stopped server, and deleting a server leaves its volumes, which go on being billed. The plugin powers the server off, records its volumes in the plugin store, deletes the server, waits until the platform no longer holds it, then deletes each volume through the API it belongs to (`l_ssd`, `scratch`, `b_ssd` through the Instance API, `sbs_volume` through Block Storage). A retry after the server is gone still deletes the recorded volumes. Only the platform's own 404 (`not_found` or `unknown_resource`) counts as gone (`AlreadyApplied`). A server with a volume type the plugin does not know is not deleted (thrown), so nothing is left behind silently. |
| Change plan | `GET .../servers/{id}/compatible-types`, `poweroff`, `PATCH .../servers/{id}` (`commercial_type`), `poweron` | The type must be in the compatible list of the server, otherwise `PackageUnknown`. Scaleway changes the type of a stopped server only, so a running server is marked first (see below), powered off, moved and powered on again. |
| Rebuild | none | The Instance API has no reinstall call. A known server answers `NotSupported`. |
| Reset root password | none | Scaleway sets no root password on a Linux server and has no call to set one. A known server answers `NotSupported`. |
| Console | none | The serial console is offered in the Scaleway console only; the API has no call that opens a session. A known server answers `NotSupported`. |
| Usage | `GET .../servers/{id}` | The power state only. Processor, memory, disk and traffic figures live in Scaleway Cockpit, a separate product with its own credentials, and are not reported. |
| Plans, images | `GET .../products/servers`, `GET .../products/servers/availability`, `GET .../images?public=true` | Every page is read (100 per page). A type at its end of service or in `shortage` is left out; a Block Storage type has no disk size of its own (`DiskBytes` empty). An image that is not `available` is left out. Images are named with their architecture and root volume type, because Scaleway lists one image per architecture and storage under the same name. |
| List servers | `GET .../servers?project=` | Pages of 100 in the zone of the settings; the cursor is the number of the next page. |
| Test connection | `GET .../servers?project=` | Never throws for a platform that cannot be reached. The count is the number of servers on the first page; Scaleway reports no version. |

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### Fail closed

A refusal is decided from the HTTP status and the `type` member of Scaleway's error body; the `message` is never read,
returned or logged. Only these answers are outcomes: `404` with `not_found` or `unknown_resource` (missing), `401` or
`403` with `denied_authentication` or `permissions_denied` (`AccessDenied`), and any other 4xx with `quotas_exceeded` or
`out_of_stock` (`LimitReached`). Everything else (429, 5xx, any other 4xx, a redirect, an answer that is not the
platform's JSON, an answer larger than 4 MiB or slower than 30 seconds, a platform that cannot be reached, a state change
that has not happened after ninety seconds, or three minutes for a power on) is thrown as a `ScalewayApiException`, so
the host keeps the service pending and retries; a service is never reported active on an unknown outcome. The exception
has a kind and carries nothing of the transport's own fault, whose text names the host and the port.

The secret key is only ever sent in the `X-Auth-Token` header, over HTTPS, to `api.scaleway.com` on port 443: a server
record that names another host or a port, or that is saved without SSL, is treated as not configured, and an answer
that finally came from another address is thrown. Ids are accepted only as canonical lower case UUIDs and zones only in
the `xx-xxx-N` form, so nothing else can reach a path.

## Credentials

The host server record supplies:

- **Host name** `api.scaleway.com` (no other host is accepted), SSL on, the port empty or 443.
- **API token**: the **secret key** of a Scaleway API key. The host stores it encrypted; it is never logged, never put in
  an address and never printed. Give the API key the `InstancesFullAccess` permission set (and `BlockStorageFullAccess`
  for Block Storage types) on the project, and nothing more.
- **Project ID** (the account id field the manifest turns on): the id of the Scaleway project every server is created
  and listed in.

## Settings

| Key | Type | Meaning |
|---|---|---|
| `zone` | text, required | The zone new servers are created in and the plans and images are read from, for example `fr-par-1`. |

## Behaviour to know

- **No root password.** Scaleway authenticates on a Linux Instance with SSH keys: the keys of the project (or of the
  organisation) and, per server, the documented `AUTHORIZED_KEY` tag. The plugin writes the client's SSH key (type and
  body, without the comment) as that tag at creation, and a create without a valid key is refused (capability
  `virtualServerSshKeyRequired`). The root password the host sends is not applied, not sent and not logged, and the
  create answers no generated password but reports the server as reached by SSH key only (`SshKeyOnly`), so the host
  stores and shows no root password.
- **Rebuild, root password reset and console** answer `NotSupported`.
- **Usage** reports the power state only.
- **Suspension** is a plugin mark plus a power off. Anyone with the project's own credentials can still start the server
  in the Scaleway console; the plugin cannot prevent that.
- **The was running mark.** A plan change powers a running server off. The plugin sets a mark in its plugin store before
  that, and the retry of an interrupted change, or the end of a refused one, powers the server on again and clears the
  mark, so a client's server is never left off by an interruption.
- **Quota and capacity.** The documented `quotas_exceeded` answer and an `out_of_stock` answer are final refusals
  (`LimitReached`). Older Instance API answers report a quota as `invalid_request_error` with a sentence in the message
  only; the plugin never reads messages, so such an answer is thrown and the host retries.

## Assumptions to verify against a real account

The plugin was not run against a real Scaleway account. Before production use, verify:

1. A create without `volumes` on a local storage type (`DEV1-S`) and on a Block Storage type (`PLAY2-NANO`) gets the
   root volume of the image, and the image list is filtered enough for the product admin (the public list is long).
2. The status code of `out_of_stock` is a 4xx; if Scaleway answers it with 5xx, a create without capacity is retried
   instead of refused.
3. The `AUTHORIZED_KEY` tag is applied at the first boot of every public image used (it relies on the Scaleway image
   tooling inside the image).
4. Deleting a server answers 204 and leaves the volumes in a state that the volume delete accepts right away; if the
   volume is still `in_use` for a moment, the terminate is thrown once and the retry deletes it.
5. The dynamic IPv4 address is released with the server and needs no delete of its own.

## Development

The build and the tests run in the dev containers, not on a host:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

## Brand assets

The Scaleway name and logo belong to their owner and are used here only to identify the integration. The logo and the
square app icon are the files the vendor serves from its own website https://www.scaleway.com/, taken unaltered:

- https://www.scaleway.com/_next/static/media/logo.364z9575fph9v.svg (the white logo, shown unaltered in the pictures on a dark ground)
- https://www.scaleway.com/favicon/website/favicon.svg (the official app icon mark, rendered unaltered to a 512 by 512 PNG with a transparent ground as `assets/icon.png`)

- `src/Innovayse.Hostpanel.Plugins.Scaleway/assets/icon.png` is the official square app icon.
- The cover and the screenshots in `screenshots/` are mock-ups of this plugin's own Hostpanel screens, drawn in the
  editable SVG sources in `design/` and rendered to 1600 by 1000 WebP. They show the official logo in the header and are
  not copies of the vendor's site.

