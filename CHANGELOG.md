# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-12

### Added

- First release: the GoDaddy registrar plugin for Hostpanel, built on `Hostpanel.Sdk` 3.6.0. It checks availability, registers a domain with the required consent and contacts, renews, transfers in, prepares an outgoing transfer, reads the authorization code, sets nameservers, auto renewal, WHOIS privacy, the registrar lock and the contact, manages DNS records and tests the connection.
- Production and the OTE test environment are kept apart: a key pair, an address and the test mode setting that do not agree are refused before anything is sent.
- The icon, cover and screenshots use the official GoDaddy logo, unchanged.
