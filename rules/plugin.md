# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for Scaleway Instances, published by Innovayse. The plugin
contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move the pin
deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.Scaleway/
  plugin.json                  the manifest the host reads
  Domain/                      pure rules and value types: ids, zones, names, references, tags, states, volumes, errors, results
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (ScalewayProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the calls the plugin makes to the platform (IScalewayApi) and its store (IScalewayMarks)
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, paths, operation labels, polling and read limits
    Dtos/                      the platform's JSON shapes (the Wire records), mapped to Domain types before they leave
    Storage/                   the marks of a server (suspended, was running) and the volumes a terminate still deletes
tests/Innovayse.Hostpanel.Plugins.Scaleway.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only: Infrastructure may use Application and Domain, Application may use Domain, Domain uses
nothing of ours. The entry point is the one Application class allowed to build the Infrastructure client, because the host
creates the plugin and the plugin has to compose itself. `Architecture/LayerDependencyTests` enforces this.

## The manifest (`plugin.json`)

- `id` is the plugin id: lower case, digits and single hyphens, never changed after release.
- `author` is `Innovayse`. `type` is `Provisioning`. `capabilities` lists `virtualServer`, `virtualServerList` and
  `virtualServerSshKeyRequired` (the create needs the client's SSH key). `serverModules` lists the module ids the plugin serves.
- `serverAccountIdLabel` turns on the account id field of the server form: the operator enters the Scaleway project id
  there, and the plugin reads it from `PanelServerConnection.AccountId`. The secret key is the API token of the server
  record, which the host stores encrypted. The one plugin setting, `zone`, is not a secret.
- `entryPoint` is the full name of the provider class and must be updated if the class moves.
- `version` equals `<Version>` in the project file and the release tag, without the `v`.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`: the host already loads it.
- **Reach the platform only through `IPanelTransport`.** The plugin never creates its own `HttpClient`.
- **The key goes only to the API's own host and port**, `api.scaleway.com` on 443, and only in the `X-Auth-Token`
  header. A server record that names another host or port, or is saved without SSL, gets no endpoint. An answer that
  finally came from another address, and a redirect, are thrown.
- **A transport fault is wrapped, never passed on.** Infrastructure turns every transport fault into a
  `ScalewayApiException` of kind `Unreachable` without the inner exception, because the message of a fault names the host
  and the port. Every unknown outcome is a `ScalewayApiException` with a kind (`RateLimited`, `ServerError`,
  `Unreachable`, `TimedOut`, `Unsettled`, `Unexpected`), and Application catches that type only.
- **JSON is read exactly**: plain `JsonSerializerOptions`, member names in their own case, numbers from numbers only.
- **An id is a canonical UUID or nothing.** Every id read from an answer or a reference passes `ScalewayIds.IsValid`, and
  a zone passes `ScalewayZones.IsValid`, before it can reach a path.
- **Time is the injected `TimeProvider`**: the deadline of a call, the pause between two reads and the total time of a wait
  (90 seconds, 180 for a power on, reads included). Tests move a fake clock and wait for nothing.
- **Scaleway sets no root password.** A Linux Instance is reached with SSH keys (the project's keys and the
  `AUTHORIZED_KEY` tag the plugin writes for the client's key). The password the host sends is never sent, logged or
  returned. Rebuild, root password reset and console sessions answer `NotSupported`: the Instance API has no call for them.
- **A power change that the platform does not undo is marked first.** A plan change sets the was running mark in the
  plugin store before the server goes off, and starts the server again and clears the mark on the retry and after a clean
  refusal. The suspended mark lives there too. Marks are never kept in server tags, because Scaleway replaces all tags at
  once; the tags the plugin writes are the service tag and the key tag, at creation.
- **Never log or report the secret key, and never put it in an address.**
- **Refusals, missing servers and unsupported operations are outcomes**, never exceptions. Throw only when the result is
  unknown (a transient answer, a rate limit, a server that is changing state, a timeout), so the host retries.
- **A refusal is decided from the HTTP status and the `type` of the error body** (`ScalewayErrors.Classify`); the
  `message` is never read, returned or logged. `not_found` and `unknown_resource` on 404, `denied_authentication` and
  `permissions_denied` on 401/403, `quotas_exceeded` and `out_of_stock` on any other 4xx. Anything else is thrown.
- **Every read of an answer is bounded**: by a size limit and by a deadline, so a slow or endless answer cannot hold a worker.
- **A state change is waited for within a bounded time** and a change that has not happened by then is thrown.
- **A vendor word is read by its exact name** (a `switch` on constants), never with `Enum.TryParse`.
- **Every operation is idempotent**, as the SDK contract states.
- **Scaleway bills a server and its volumes until they are deleted, and deleting a server leaves its volumes.** Terminate
  powers the server off, records its volumes in the plugin store, deletes the server and then each volume through the API
  it belongs to (Instance or Block Storage). A retry after the server is gone still deletes the recorded volumes.
- **A create is keyed on the name and a `hostpanel-service-<id>` tag**: Scaleway does not keep names unique, so the
  plugin looks the name up first and treats only a server that carries the tag of the same service as its earlier
  attempt; that attempt is powered on if it stopped before that step.
- **No external product names, internal system names or real server data** in code, comments, fixtures or documentation.

## Signing and release

An uploaded package carries a detached Ed25519 signature, `plugin.sig`, at its root, made by the release workflow in the
protected `release` environment. The private key never enters this repository.

1. Bump `<Version>` in the project file, `version` in `plugin.json`, and add a `CHANGELOG.md` section headed `## [X.Y.Z]`
   with at least 10 characters of notes.
2. Merge to `main`; `ci.yml` must be green.
3. Push the tag `vX.Y.Z`. `release.yml` verifies the versions, builds and tests, then stops at the `release` environment,
   signs the package and uploads it to the plugin marketplace.
