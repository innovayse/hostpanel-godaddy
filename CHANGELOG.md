# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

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

