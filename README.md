# Hostpanel GoDaddy plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

A domain registrar plugin for [Hostpanel](https://github.com/innovayse/hostpanel) that sells and manages domains through
the GoDaddy Domains API. It is owned and published by Innovayse. It is an external plugin: a separate .NET class library
that references only the published `Hostpanel.Sdk` package and implements `IRegistrarOperationsPlugin`.

- Plugin id: `godaddy`, type `Registrar`, capabilities `registrarOperations`, `registrarDomainList` and
  `registrarSuggestions`, manifest version 2. It needs a host from 0.12.0, the first one that ships the SDK this plugin is built on and the first that passes the agreement, the role contacts and
  the new optional interfaces.
- SDK: `Hostpanel.Sdk` **3.19.0** from nuget.org, pinned in `Directory.Packages.props`.
- Target: `net8.0`.
- License: proprietary, all rights reserved by Innovayse (see `LICENSE`).

## What it does

One plugin instance serves one GoDaddy account, which arrives with each call as the `RegistrarConnection` the admin
saved. The plugin keeps no state between calls. The reference of a domain is its name, in lower case, the same on the
first call and on every repeat.

- **Check availability** (`GET /v1/domains/available`): Asks for the full check. A name is reported available only when
  GoDaddy says so and says the answer is definitive.
- **Register** (`GET /v1/domains/{domain}`, `GET /v1/domains/agreements`, `POST /v1/domains/purchase`): The account is
  read first: a domain it holds is answered `AlreadyApplied` with its reference and nothing is bought. The consent
  carries the agreements listed for the top level domain, and the address and the time of the buyer's acceptance that
  the host passes (see "The consent address" below). Each of the four roles gets its own contact when the host passes
  one and the registrant otherwise. Every contact must have a street, a city, a state, a postal code and a two letter
  country (the documented address requires them), or it is refused as `ContactInvalid` before anything is sent. A
  registration that carries attributes of the registry (extended attributes) is refused as `TldNotSupported`, because
  the plugin has no confirmed way to send them and would otherwise buy the domain without them. The
  `privacy` flag of the body carries the wish for WHOIS privacy. A 409 is read as a taken name, `DomainUnavailable`,
  which is an assumption (see below).
- **Transfer in** (the same reads, then `POST /v1/domains/{domain}/transfer`): A domain the account already holds, under
  way or complete, is `AlreadyApplied`. The period is the years the host asks for, 1 to 10 (GoDaddy takes no
  more than 10 years in total, counting the current registration). Contacts and extended attributes are handled as in
  a registration. A domain that is not open for a transfer (GoDaddy answers 409) is `TransferNotAllowed`.
- **Renew** (`GET /v1/domains/{domain}`, `POST /v1/domains/{domain}/renew`): Idempotent through `CurrentExpiresAt`: when
  the expiry GoDaddy shows is already at or past that date plus the years, the answer is `AlreadyApplied` and nothing is
  sent. The answer of GoDaddy carries no expiry, so the order has none; `CheckDomainActive` reads it.
- **Check an order** (`GET /v1/domains/{domain}`): Active ends the polling, a word that ends the order or takes the
  domain away is refused, every other word keeps polling (see below).
- **Prepare an outgoing transfer** (`PATCH /v1/domains/{domain}`): Unlocks the domain; one that is not locked is
  `AlreadyApplied`.
- **Authorization code** (`GET /v1/domains/{domain}`): A domain with no code to show is refused as not transferable.
- **Nameservers** (`PATCH /v1/domains/{domain}`): The same servers, in any order and case, are `AlreadyApplied`.
- **Auto renewal, lock** (`PATCH /v1/domains/{domain}`): A state that is already as wanted is `AlreadyApplied`.
- **WHOIS privacy** (`GET /v1/domains/{domain}`): A domain already in the wanted state is `AlreadyApplied`; a change is
  `NotSupported` (see below). Privacy is bought with the registration or the transfer, through the `privacy` flag of
  their bodies.
- **Read and replace the contact** (`GET /v1/domains/{domain}`, `PATCH /v1/domains/{domain}/contacts`): The registrant
  is read back. A change sends the four contacts together, a role the host has no contact for getting the
  registrant. It is `AlreadyApplied` only when GoDaddy shows all four contacts and each equals the wanted one. A
  change that carries extended attributes is refused as `TldNotSupported`.
- **List the domains of the account** (`GET /v1/domains?limit=100&marker=`): One page per call. The cursor is the last
  domain of the page before, sent as the `marker`; a page shorter than the limit is the last. A domain that left the
  account (a cancelled one, one transferred out) is not listed, so the host does not import it. A cursor that is not a
  domain name is refused and never sent.
- **Suggest names** (`GET /v1/domains/suggest?query=&tlds=&limit=`): The names GoDaddy proposes, in lower case, none
  twice, a name that is not a domain name dropped and no more than the limit answered. A suggestion is not a promise
  that the name is free, so the host checks the availability itself, and no premium price is claimed.
- **DNS records** (`GET /v1/domains/{domain}/records`, `GET`, `PUT` and `DELETE` on
  `/v1/domains/{domain}/records/{type}/{name}`, `PATCH /v1/domains/{domain}/records`): See below.
- **Test the connection** (`GET /v1/domains?limit=1`): Never throws for a GoDaddy that cannot be reached; a rejected key
  pair is `AuthenticationFailed`. It records no agreement, so it needs no `client_ip`. No version or count is made up.
- **Status** (`GET /v1/domains?limit=1`): The optional `IPluginStatus`, shown on the Integrations page. It reads the saved
  settings and runs the connection test with them. Healthy for a production account that works, degraded for a working
  account with no usable consent address (every registration and transfer without the address of the buyer would be
  refused, and the sentence says so, because the contract has no refusal reason for a configuration fault) or for
  the OTE test environment, unavailable for missing settings, a refused key pair or a GoDaddy that does not answer. The sentence for a refused key pair names the
  account size limit below as the other cause.

All calls go through the host's `IPanelTransport`; the plugin never creates its own `HttpClient`.

### DNS records

GoDaddy edits a zone one set at a time, a set being every record of one type and name, and gives no id to a single
record. Add, update and delete read the set they touch with the documented read of one type and name,
`GET /v1/domains/{domain}/records/{type}/{name}`, find the record by type, name and value, and write the set that
results (`PATCH` to add, `PUT` to replace a set, `DELETE` to remove one). A record that is already there is
`AlreadyApplied` on add, a record that is gone is `AlreadyApplied` on delete, and an update whose result is already in
its set is `AlreadyApplied`. A record that changes its type or name reads both sets, is added to the new one first and
then removed from the old one, so an interruption never loses it and a repeat finishes the move. The record ids of the
contract are always empty.

Listing the records of a domain is the one operation that reads the whole zone, with `GET /v1/domains/{domain}/records`.
The published Domains v1 OpenAPI file has no such read (it has the read of one type and name, and the writes), but the
records guide of the documentation names it, and the host needs the list. This is a choice: the plugin keeps the read
the guide names, and it is listed under "Assumptions" below so that it is checked on the OTE environment. If GoDaddy
turns out to refuse it, listing becomes `NotSupported` and nothing else changes.

Supported types are A, AAAA, CNAME, MX, TXT and NS. A service record needs a port and a weight the contract has no
member for, so it is refused when written and left out when the zone is read, together with the types the contract does
not know (SOA, CAA).

### Status words

The `statuses` filter of `GET /v1/domains` in the published Domains v1 OpenAPI file lists 225 status words for a domain.
The plugin reads a word by exact name or by a terminal prefix, never by parsing it. `ACTIVE` is active. A word that
starts with `FAILED_`, `CANCELLED_` or `UPDATED_OWNERSHIP_`, and the words `CANCELLED`, `CONFISCATED`,
`EXPIRED_REASSIGNED`, `REVERTED`, `TRANSFERRED_OUT` and `UPDATED_OWNERSHIP`, end an order or take the domain out of the
account, so they are refused and the host stops polling. The file lists 22 such words today, and a new `FAILED_` word is
terminal without a release. The other 202 words are states that can still change (pending work, waiting for the owner,
held, locked, parked, suspended and so on, and the `PENDING_FAILED_*` steps of work under way), so they keep polling. A
word the file does not list is read as pending too, which never reports an order as done or as failed on a guess; the
host stops polling by its own limit.

### Refusals and the answers that throw

A refusal is decided from the HTTP status and the structured error code only, and only for the statuses the
documentation gives for one: 400, 401, 403, 404, 409 and 422. 401 and 403 are `AccessDenied`. The codes of the published
error guide are the only codes placed: `DOMAIN_NOT_AVAILABLE` is `DomainUnavailable`, `NO_PAYMENT_PROFILE` and
`BILLING_DECLINED` (on a 422, or a 403) are `InsufficientFunds`, and `INVALID_BODY` is a rejected body, which is
`ContactInvalid` when a field path it names starts with `contact` (the documented `contactAdmin`, `contactBilling`,
`contactRegistrant` and `contactTech`) and the reason the operation gives otherwise. A 409 on a registration is read as
a taken name (`DomainUnavailable`), which is an assumption listed below, because the published file documents a 409 for
a transfer in and a renewal but not for a registration; on a transfer in it is a domain that is not open for it
(`TransferNotAllowed`); on any other call it is the generic reason. A 404 means the account does not hold the domain, by
its status alone, because the error guide names no code for it, but only for the read of one domain
(`GET /v1/domains/{domain}` and the reads of its records); a 404 on any other call is not understood. Everything else
throws `GoDaddyUnexpectedReplyException`: a 400 or 422 with a code the error guide does not name (the codes
`UNAVAILABLE_DOMAIN`, `DUPLICATE_DOMAIN` and `UNAVAILABLE_TLD` of an earlier API among them), a field path that is not a
contact path, a payment required answer (402, which no call documents), a redirect and any other status. So a purchase
is never reported as refused on a guess, and the host retries after it has read the state again. A missing consent
address is refused as the generic reason `Other`, because the contract has no reason for a missing setting and
`AccessDenied` is kept for credentials.

Rate limiting (429), a server error (5xx), a missed deadline and a transport failure throw
`GoDaddyUnavailableException`, whose `Kind` says which of the four it was (`RateLimited`, `ServerError`, `Timeout`,
`Unreachable`). The deadline runs on the plugin's `TimeProvider`.

### Not offered

The plugin offers an operation only when GoDaddy's Domains API has it. These answer `NotSupported`:

- Cancelling an incoming transfer. The Domains v1 API this plugin calls has no call for it. Domains v2 has
  `POST /v2/customers/{customerId}/domains/{domain}/transferInCancel`, but it needs the customer id of the account (a
  UUID, not the shopper number), which the connection the host passes does not carry.
- Switching WHOIS privacy on or off for a domain the account holds. The published Domains v1 file has no privacy path at
  all, and the Domains v2 call needs the customer id of the account, which the connection the host passes does not
  carry. A domain already in the wanted state is still answered `AlreadyApplied`; privacy is bought with the
  registration or the transfer.
- The price list of the top level domains (`GetTldPricingAsync`). The list of top level domains
  (`GET /v1/domains/tlds`) holds only names and types. Prices come only from the availability check of one domain name
  (`GET /v1/domains/available`, v3 `GET /v3/domains/check-availability`), which prices the registration alone, with no
  transfer or renewal price, and the pricing context the host passes names no top level domain. A list built from
  hundreds of availability calls would be slow, would spend the rate limit of the key and would have no transfer or
  renewal prices, so the plugin answers `NotSupported` and the host keeps the prices it holds.
- The WHOIS lookup (`IRegistrarWhoisPlugin`). None of the Domains v1, v2 or v3 references on developer.godaddy.com
  (https://developer.godaddy.com/en/docs/api-users/domains/manage) has a WHOIS or RDAP query path. The contacts of a
  domain the account holds are read through `GET /v1/domains/{domain}/contacts`, but that is the registrant data of the
  account, not the public WHOIS record, and it cannot look up a name the account does not hold, which the interface
  requires.
- E-mail forwarding (`IRegistrarEmailForwardingPlugin`). The only forwarding GoDaddy's Domains API has is domain
  forwarding, an HTTP redirect rule (v2, masked or unmasked, 301 or 302). It redirects a web address and does not
  forward mail, so it cannot carry the rule of a mailbox. GoDaddy's mail forwarding belongs to its e-mail products,
  which the Domains API does not reach.
- Child nameserver hosts, DNSSEC records and the restore of a domain from redemption (the optional interfaces
  `IRegistrarChildNameserversPlugin`, `IRegistrarDnssecPlugin` and `IRegistrarRestorePlugin`). They are Domains v2 calls
  for one customer: the v2 file declares bearer authentication only, and the calls need the customer id of the account,
  which the connection the host passes does not carry. They wait for the move to a bearer token described below.
- The balance of the account. GoDaddy charges the payment method of the account and has no prepaid balance to read.
- The DNS management switch (`IRegistrarDnsManagementPlugin`) is not implemented. The WHOIS lookup and e-mail
  forwarding are not implemented either, for the reasons above. The manifest declares none of these capabilities.

Premium domains are not sold: the plugin sends no price consent, so GoDaddy refuses them and the refusal is passed on.
The registry attributes some top level domains ask for (extended attributes) are not sent either: an order that carries
them is refused as `TldNotSupported`, because the plugin has no confirmed way to carry them. The purchase schema call
`GET /v1/domains/purchase/schema/{tld}` exists and is the place to start when that is added.

## How a repeat stays safe

- **State first.** Every change reads what the account holds before it sends anything, so a retry after a lost answer
  finds the work done. A registration or a transfer looks at the account before it orders; a purchase counts only when
  GoDaddy answers with an order.
- **Unknown results throw.** Rate limiting (429), a server error (5xx), a missed deadline, a transport failure (without
  its cause) and an answer that is not GoDaddy's throw, so the host retries. A refusal is an outcome: it is decided from
  the HTTP status and the structured error code only, never from message text, which can echo what the caller sent. The
  plugin never retries by itself.
- **Bounded reads.** A whole call runs under one deadline of 30 seconds, and an answer longer than 4 MiB, announced by
  its length or found while reading, is not read to the end. An answer that did not come from the host, scheme
  and port of the environment (a redirect the transport followed) is not trusted, and a connection that breaks off while
  the body is read is an unreachable GoDaddy.
- **Tracking id.** Every call carries an `X-Request-Id` of its own, and the exception of a lost answer names it, so a
  lost purchase can be matched in GoDaddy's logs. The documentation describes it as a client provided id for tracking a
  request. It is not an idempotency key: the Domains API has none, which is why the state is read before every order.
- **Exact words.** Status words, record types and error codes are matched by exact name against fixed tables; nothing is
  parsed into an enum.

## Credentials and environments

The host builds the `RegistrarConnection` from the saved settings by the `connectionRole` each setting declares in
`plugin.json` (SDK 3.19.0), whatever the setting is called:

- `api_username` (role `accountName`) sets the connection member `AccountName`: The key of the GoDaddy API key pair. Stored encrypted.
- `api_key` (role `apiKey`) sets the connection member `ApiKey`: The secret of the same pair. Stored encrypted.
- `client_ip` (role `clientIp`) sets the connection member `ClientIp`: The address recorded with the agreements as the address of the
  person who accepted them. It is only a fallback (see below). A registration and a
  transfer that come without the address of the buyer are refused as `Other` when it is missing, and nothing is sent:
  the contract has no reason for a configuration fault, so the status on the Integrations page names it with a sentence
  of its own. The connection test does not need it.
- `test_mode` (role `testMode`) sets the connection member `TestMode`: Use the OTE test environment.

### The consent address

GoDaddy records who accepted the agreements with every registration and transfer. The host passes the address of the
buyer and the moment of the acceptance with the order, and the plugin records exactly those. An address of the buyer
that is not a full IPv4 or IPv6 address is refused as `Other` and nothing is sent; it is never replaced by the saved
one.

The saved `client_ip` is a transitional fallback. While a host sends no agreement, the plugin records the saved address
and the time of its own clock, as before, so it keeps selling on such a host. When every supported host sends the
agreement, the fallback and the `client_ip` setting go (a setting removal, not a rename), and so does the sentence about
a missing address on the Integrations page. Until then the status keeps that sentence.

### Access to the Domains API for small accounts

GoDaddy limits who may use the Domains API. As far as GoDaddy's help page and its support state it, an account needs at
least one active domain for the Domains API and 50 or more active domains for the availability check; the rule has
changed more than once, so confirm the current one with GoDaddy before you rely on a figure. An account below the limit
is answered 403 `ACCESS_DENIED`, whatever the key, and the test environment (OTE) is not limited. The plugin cannot tell
that refusal from a wrong key pair, because both are an access refusal: an operation answers `AccessDenied`, and the
status on the Integrations page says in a sentence that the account size limit is the other cause. The help of the API
key setting says it too.

The pair goes in the `Authorization: sso-key {key}:{secret}` header and nowhere else. A key or secret with a character
outside letters, digits, hyphen and underscore is refused before anything is sent.

The current GoDaddy documentation recommends a personal access token (`Authorization: Bearer`), which Domains v3
requires. The plugin calls the Domains v1 API, for which the documentation says the `sso-key` credential is still
supported (and a personal access token is accepted as well). It also marks `sso-key` as deprecated for Domains through
2026. The plugin keeps `sso-key` for now, in the one place that builds the header (`GoDaddyHttp`), and the key pair is
the only credential the host passes. Check on the OTE environment that the key pair is still accepted before a release.

The plan for the move, which needs a live account and the host to pass a token before it can start:

1. The one place that builds the header is `GoDaddyHttp`; the move changes that class and the two secret settings
   (`api_username`, `api_key`), which become one personal access token. Add the token as a new setting and read the old
   pair as a fallback for one release (`rules/naming.md` forbids renaming a setting), then remove the pair.
2. The published Domains v2 OpenAPI file (`https://developer.godaddy.com/openapi/domains-v2.json`) declares bearer
   authentication only, so the customer scoped v2 calls (cancel a transfer in, change privacy, redemption) cannot be sent
   with `sso-key` at all. They also need the customer id of the account (read with `includes=customerId` on
   `GET /v1/shoppers/{shopperId}`) and answer 202, so the result is read from the action of the domain afterwards. They
   wait for the move; until then the operations answer not supported.
3. Domains v3 (`https://developer.godaddy.com/openapi/domains-v3.json`) takes a bearer token as well, and is the target
   for the calls the v1 API lacks.

Production (`https://api.godaddy.com`) and the OTE test environment (`https://api.ote-godaddy.com`) never mix.
`GoDaddyConnection` picks the address in one place: with the test mode on the address is the OTE host, with it off the
production host. A saved address is accepted only when it is the plain https address of the host of the same
environment; anything else, including the other environment's address, is refused and nothing is sent (`AccessDenied`,
or `NotConfigured` for the connection test). Use a key pair made for the environment you select.

## Assumptions to verify against GoDaddy

The tests run against a fake GoDaddy written from the published Domains v1 and v2 OpenAPI files and the guides, not
against the real one. No call has been made to GoDaddy. What the published files and guides state is not listed here.
These are the points that are still unverified; check them on the OTE environment before the first release:

- The `sso-key` credential is still accepted on the Domains v1 API. The documentation marks it as deprecated for Domains
  through 2026; this is a release check, and the plan is above.
- The exact current eligibility rule of the Domains API for small accounts (see above), and that the refusal is a 403
  `ACCESS_DENIED` on every call and not on the availability check alone.
- The host maps `api_username` to the connection's account name and `api_key` to its API key, and passes `client_ip` and
  `test_mode`.
- `GET /v1/domains/{domain}` answers a domain the account does not hold with a 404 (the guide names no code for it, and
  the plugin does not read one), and the reads of one set of such a domain are answered the same way. Every first
  registration depends on it.
- The read of the whole zone, `GET /v1/domains/{domain}/records`, which the records guide names and the OpenAPI file
  lacks, works. It is used only to list the records of a domain.
- A 409 answers a registration of a name that is taken. The published file documents a 409 for a transfer in and a
  renewal but not for a registration; the plugin reads the status alone.
- The funding codes come on a 422 or a 403, and `INVALID_BODY` with a path starting `contact` comes on a 400 or a 422.
- The detail of a domain carries `status`, `expires`, `renewAuto`, `privacy`, `locked`, `nameServers`, `authCode` and
  `contactRegistrant`. A flag that is left out is read as off.
- A status word of a new order is one of the list in the documentation. The detail of a domain of the v2 API shows a
  shorter set (for example `PENDING_REGISTRATION`); the plugin reads such a word as pending.
- A registered or transferred domain shows in the account at once, so `CheckDomainActive` does not answer not found for
  a domain that was just ordered.
- `GET /v1/domains/agreements?tlds=&privacy=&forTransfer=` lists the agreement keys the purchase wants. The new
  documentation spells the privacy flag of the agreements query and of the domain detail `v1-privacy` in places (its
  curl example shows `?tlds=string&v1-privacy=true`), probably a documentation slip; check which spelling GoDaddy
  accepts.
- `POST /v1/domains/purchase`, `POST /v1/domains/{domain}/renew` and `POST /v1/domains/{domain}/transfer` answer an
  `orderId` when they take the order.
- The contact phone is accepted in the form the host gives it (`+1.5550100`), and the country as an ISO 3166 alpha-2
  code.
- The list of the domains of the account (`GET /v1/domains`) writes an internationalized name in punycode (`xn--`),
  which the plugin lists as it is; a Unicode name is converted to punycode, so the name and the cursor are always the
  ASCII form. A row that holds no domain name at all makes the page throw instead of being left out, because a listing
  must hold every domain exactly once.
- The consent address in `agreedBy` may be an IPv4 or an IPv6 address.
- `GET /v1/domains` takes the last domain of the page before as the `marker` and does not list it again, so following
  it lists every domain once. The list is read with a limit of 100, and it answers every status, which the plugin
  filters itself.
- `GET /v1/domains/suggest` takes the top level domains as one comma separated `tlds` value, as the published file
  declares it (a form style query value that is not exploded), and answers a list of objects with a `domain` member.
- A transfer in takes a `period` of 1 to 10 years, no more than 10 in total with the current registration, as the
  published file says. The plugin checks only 1 to 10 and GoDaddy refuses a total above 10.
- The domain detail carries `contactAdmin`, `contactBilling` and `contactTech` next to `contactRegistrant`.

## Development

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The marketplace pictures in `screenshots/` are rendered from the SVG sources in `design/`.

Read `rules/` before changing anything. Releases are described in `rules/plugin.md`.

### Refreshing the status words

The status words are copied by hand from the `statuses` filter of `GET /v1/domains` in the published Domains v1 OpenAPI
file, `https://developer.godaddy.com/openapi/domains-v1.json`. No test reads that file, because no test uses the
network, so a change in it goes unseen until someone compares. Compare before every release, and whenever GoDaddy
announces a change to the domain statuses. This command prints the words one to a line (add `| wc -l` for the count, 225
on 2026-11-12):

```bash
curl -s https://developer.godaddy.com/openapi/domains-v1.json \
  | jq -r '.paths["/v1/domains"].get.parameters[] | select(.name == "statuses") | .schema.items.enum[]'
```

When a word or the count differs from the tables, change these together:

1. The tables in `tests/Innovayse.Hostpanel.Plugins.GoDaddy.Tests/Support/DocumentedStatusWords.cs`: a new word goes
   into `FailedWords` when it ends an order or takes the domain out of the account, and into `PendingWords` otherwise; a
   word that is gone is deleted from its table.
2. `src/Innovayse.Hostpanel.Plugins.GoDaddy/Domain/GoDaddyStatusWords.cs`, only for a new terminal word that does not
   start with `FAILED_`, `CANCELLED_` or `UPDATED_OWNERSHIP_`: add it to the words of that class that are failed by
   their full name.
3. `DocumentedWords` in `GoDaddyStatusWordsTests`: the new count. `DocumentedWords_AreAllPlacedInATable` fails while the
   tables, with the active word, and the count disagree, and `Parse_DocumentedTerminalWord_IsFailed` fails for a
   terminal word the source does not read as failed.
4. The counts written in prose: the "Status words" section above (the total, the terminal words and the others) and the
   summaries of `GoDaddyStatusWords` and `DocumentedStatusWords`.
5. A `CHANGELOG.md` entry under `[Unreleased]`.

## Brand assets

The GoDaddy name and logo belong to their owner and are used here only to identify the integration. The wide logo comes from
the GoDaddy Inc. newsroom, media resources page (https://aboutus.godaddy.net/newsroom/media-resources/default.aspx, "Our
Logo"):

- `src/Innovayse.Hostpanel.Plugins.GoDaddy/assets/icon.png` is the square app icon that the GoDaddy website serves,
  unchanged. The listing shows it small and on dark backgrounds, where the wide logo below is not readable.
- `design/godaddy-logo.svg` is the light logo file for dark backgrounds, `GD_LOCKUP_RGB_BW_DARK_BG.svg`
  (https://s23.q4cdn.com/406380394/files/images/media_resources/2022/GD_LOCKUP_RGB_BW_DARK_BG.svg), unchanged apart from
  the same role and title.
- The cover and the screenshots show that light logo on the dark ground it is made for, with clear space around it.
  Their drawings are made-up interface sketches with made-up data.

