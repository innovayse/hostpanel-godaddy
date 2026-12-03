# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-02

### Changed

- Built on `Hostpanel.Sdk` 3.19.0; `minHostVersion` is 0.12.0, the first host release that ships it.
- The operator documentation now states why the TLD price list, the WHOIS lookup and e-mail forwarding are not offered, with the GoDaddy Domains API evidence for each.

## [1.3.2] - 2026-11-25

### Fixed

- The minimum Hostpanel version is now 0.10.0, the first host that ships the plugin SDK this package is built on. The marketplace refused version 1.3.1 because the minimum was lower, so that version was never published.

## [1.3.1] - 2026-11-25

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.3.0] - 2026-11-21

### Added

- The list of the domains the account holds (`IRegistrarDomainListPlugin`, capability `registrarDomainList`), read with `GET /v1/domains` one page of 100 at a time. The cursor is the last domain of the page before, sent as the `marker`. A domain that left the account, such as a cancelled one or one transferred out, is not listed.
- Domain name suggestions (`IRegistrarSuggestionsPlugin`, capability `registrarSuggestions`), read with `GET /v1/domains/suggest`. The names come back in lower case, none twice, with anything that is not a domain name dropped and no more than the limit the host asked for. No premium price is claimed, and the host checks the availability itself.
- Each of the four contact roles of a registration, a transfer and a change of contacts can carry its own contact. A role the host has no contact for gets the registrant. A change of contacts is `AlreadyApplied` only when GoDaddy shows all four contacts and each equals the wanted one.
- The transfer period: the years the host asks for, 1 to 10, are sent as the `period` of the transfer.

### Changed

- The consent of a registration or a transfer records the address and the moment of the buyer's acceptance that the host passes with the order. An address that is not a full IPv4 or IPv6 address is refused as `Other` and nothing is sent, and it is never replaced by the saved one. The saved `client_ip` is kept only as a transitional fallback for a host that sends no agreement, and it goes, with its setting, when every supported host sends it. The help text of the setting says so. The rule for what a consent address is now lives in one place.
- An order or a change that carries attributes of the registry (extended attributes) is refused as `TldNotSupported` instead of being sent without them, because the plugin has no confirmed way to send them.
- The connection test reads a page of the list of domains, so an answer that is not a list of domains counts as a GoDaddy that cannot be read.
- `minHostVersion` is 0.8.0, the first host that passes the agreement, the role contacts and the new optional interfaces.

## [1.2.0] - 2026-11-21

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0, pinned to exactly that version. The settings in `plugin.json` now declare their `connectionRole`: `api_username` is the account name, `api_key` the API key, `client_ip` the client address and `test_mode` the test mode, so the host builds the connection from the saved settings by role and not by the name of the setting. A test pins the roles. `minHostVersion` is unchanged: the roles only add information, so the plugin keeps loading on every host it loaded on before.

## [1.1.0] - 2026-11-20

### Added

- The optional `IPluginStatus`: the Integrations page shows the connection test (`GET /v1/domains?limit=1`) run with the
  saved settings. A production account that works is healthy; the OTE test environment, and a working account with no
  usable consent address, are degraded, each with a sentence of its own, so a missing consent address is a named
  configuration problem and not only the generic refusal `Other` of an operation; missing settings, a refused key pair
  and a GoDaddy that does not answer are unavailable. The detail never carries the key, the secret or a word GoDaddy
  wrote.
- `GoDaddyConfigKeys` holds the keys of the four settings once.

### Changed

- The help of the API key setting and the README say that GoDaddy opens the Domains API only to accounts with enough
  domains and refuses a smaller account whatever the key, and the status sentence for a refused key pair names it. The
  README states the rule as far as GoDaddy's help page gives it and lists it under the points to verify.
- The README holds the plan for the move from `sso-key` to a bearer token, and records that the published Domains v2 file
  accepts bearer authentication only, so the customer scoped calls wait for it.
- Built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. `sdkVersion` in `plugin.json` stays `1.0`, the one value the
  host supports.
- The README tells how to refresh the status words and their count, which are copied by hand from the published Domains
  v1 OpenAPI file: the address of the file, the command that lists the words and the places to change together.
- The test of the contact members asserts with `Assert.NotNull` that every role holds a contact, instead of using the
  null forgiving operator without a reason.

## [1.0.1] - 2026-11-12

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The mask printed in place of a secret is `SecretMask.Text` of the SDK. The local `GoDaddyMask` is deleted.
- The call to GoDaddy uses `PluginHttp` of the SDK for the send, the bounded read of the body and the check of the
  final host, instead of a hand-written read, host check and deadline. A refused or dropped connection arrives as a
  `PluginHttpException` with the `Transport` fault, which is mapped to the plugin's own errors in one place. The
  deadline still covers the whole call.
- The tests run `PluginHttpContract.AssertRedirectIsNotFollowedAsync` on the transport.

## [1.0.0] - 2026-11-12

### Added

- First release: the GoDaddy registrar plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It checks availability,
  registers a domain with the required consent and contacts, renews, transfers in, prepares an outgoing transfer, reads
  the authorization code, sets nameservers, auto renewal, the registrar lock and the contact, manages DNS records and
  tests the connection. WHOIS privacy is bought with the registration or the transfer; changing it for a held domain is
  not supported.
- Production and the OTE test environment are kept apart: a key pair, an address and the test mode setting that do not
  agree are refused before anything is sent.
- A refusal is placed only from the statuses and codes the GoDaddy documentation gives: `DOMAIN_NOT_AVAILABLE`,
  `INVALID_BODY` with a `contact` field path, and the funding codes `NO_PAYMENT_PROFILE` and `BILLING_DECLINED`, which
  are an out of funds refusal. Payment required (402), any other status and a 400 or 422 with another code throw instead
  of being reported as a refusal. A 404 on the read of a domain means the account does not hold it, by its status alone.
  A 409 on a registration is read as a taken name; this is an assumption, because the published file documents a 409 for
  a transfer in and a renewal but not for a registration, and the README lists it for the sandbox.
- The status words are read against the 225 of the `statuses` filter of `GET /v1/domains` in the published Domains v1
  OpenAPI file. A word that starts with `FAILED_`, `CANCELLED_` or `UPDATED_OWNERSHIP_`, and `CANCELLED`, `CONFISCATED`,
  `EXPIRED_REASSIGNED`, `REVERTED`, `TRANSFERRED_OUT` and `UPDATED_OWNERSHIP`, are terminal, so an order in one of those
  states is no longer polled for ever and a new `FAILED_` word needs no release.
- The answer of a call is refused when it is announced as longer than the limit, when it did not come from the host,
  scheme and port of the environment, and a transport failure, also one that breaks off the body, leaves without its
  cause. Every call carries an `X-Request-Id` tracking id,
  which an exception of a lost answer names.
- A registration, a transfer and a contact need the state and the postal code the documented address requires. A missing
  consent address is refused as `Other`, not as an access failure, and the connection test no longer needs it.
- Credentials: the key pair is sent as `sso-key`, which the documentation still supports for the Domains v1 API but
  marks as deprecated for Domains through 2026 (a personal access token is accepted there too and is required by Domains
  v3). The plugin keeps `sso-key` until the host can pass a token.
- The icon, cover and screenshots use the official GoDaddy logo, unchanged.

