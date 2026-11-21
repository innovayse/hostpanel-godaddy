using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.GoDaddy.Tests.Support;

/// <summary>
/// A GoDaddy Domains API written from its documentation, kept in memory behind an HTTP message handler. It holds a few
/// domains and their zones, checks the key pair, applies the changes it is sent and records every request, so a test
/// can ask both what the plugin answered and what it sent.
/// </summary>
internal sealed class FakeGoDaddyServer : HttpMessageHandler
{
    /// <summary>The key pair the fake accepts, in the form of the authorization header.</summary>
    private readonly string _authorization;

    /// <summary>The domains of the account, by name.</summary>
    private readonly Dictionary<string, FakeDomain> _domains = new(StringComparer.Ordinal);

    /// <summary>The zones, by domain name.</summary>
    private readonly Dictionary<string, List<FakeRecord>> _zones = new(StringComparer.Ordinal);

    /// <summary>The number the next order gets.</summary>
    private long _nextOrder = 1000;

    /// <summary>Initializes a new instance of the <see cref="FakeGoDaddyServer"/> class.</summary>
    /// <param name="key">The key the fake accepts.</param>
    /// <param name="secret">The secret the fake accepts.</param>
    public FakeGoDaddyServer(string key, string secret)
    {
        _authorization = "sso-key " + key + ":" + secret;
    }

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Gets the names a registration is refused for as unavailable.</summary>
    public HashSet<string> TakenNames { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets a value that makes every purchase fail for lack of funds, as the error guide documents it: a 422
    /// with the code of a missing payment profile.
    /// </summary>
    public bool OutOfFunds { get; set; }

    /// <summary>Gets or sets the status word a domain gets when it is registered.</summary>
    public string StatusOfNewDomain { get; set; } = "ACTIVE";

    /// <summary>
    /// Gets or sets a function that may answer a request itself; it returns null to let the fake answer.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Interceptor { get; set; }

    /// <summary>
    /// Gets or sets a test that picks the requests whose answer is lost: the fake applies the request and then answers
    /// with a server error, as a network that drops the answer would.
    /// </summary>
    public Func<RecordedRequest, bool>? LoseAnswerWhen { get; set; }

    /// <summary>Gets the mutating requests (everything but GET) received so far.</summary>
    public IReadOnlyList<RecordedRequest> Changes =>
        Requests.Where(request => request.Method != HttpMethod.Get).ToList();

    /// <summary>Puts a domain in the account, with an empty zone.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="domain">The domain.</param>
    public void AddDomain(string name, FakeDomain domain)
    {
        _domains[name] = domain;
        _zones[name] = [];
    }

    /// <summary>Gets a domain of the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The domain.</returns>
    public FakeDomain DomainOf(string name)
    {
        return _domains[name];
    }

    /// <summary>Tells whether the account holds a domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>True when it does.</returns>
    public bool Holds(string name)
    {
        return _domains.ContainsKey(name);
    }

    /// <summary>Gets the zone of a domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The records, which a test may add to.</returns>
    public List<FakeRecord> ZoneOf(string name)
    {
        return _zones[name];
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var recorded = await RecordedRequest.ReadAsync(request, cancellationToken);
        Requests.Add(recorded);

        // A real handler tells the response which request it answers.
        var response = Answer(recorded, request.RequestUri ?? throw new InvalidOperationException("No address."));
        response.RequestMessage ??= request;
        return response;
    }

    /// <summary>Answers a request the way the fake GoDaddy does, or the way a test scripted.</summary>
    /// <param name="recorded">The request as recorded.</param>
    /// <param name="uri">The address.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Answer(RecordedRequest recorded, Uri uri)
    {
        if (Interceptor?.Invoke(recorded) is { } scripted)
        {
            return scripted;
        }

        if (recorded.Authorization != _authorization)
        {
            return Error(HttpStatusCode.Unauthorized, "UNABLE_TO_AUTHENTICATE");
        }

        var answer = Route(recorded, uri);
        return LoseAnswerWhen?.Invoke(recorded) == true
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : answer;
    }

    /// <summary>Builds a JSON answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The value to write.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Json(HttpStatusCode status, JsonNode value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(value.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>Builds an error answer in GoDaddy's shape.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="code">The error code.</param>
    /// <param name="paths">The field paths the error names.</param>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Error(HttpStatusCode status, string code, params string[] paths)
    {
        var fields = new JsonArray();
        foreach (var path in paths)
        {
            fields.Add(new JsonObject { ["code"] = "INVALID", ["message"] = "The field is wrong.", ["path"] = path });
        }

        return Json(
            status,
            new JsonObject { ["code"] = code, ["message"] = "Something is wrong.", ["fields"] = fields });
    }

    /// <summary>
    /// Builds the answer to a domain the account does not hold: a 404. The error guide names no code for it, so the
    /// body carries none.
    /// </summary>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Absent()
    {
        return Json(HttpStatusCode.NotFound, new JsonObject { ["message"] = "Nothing is held under that name." });
    }

    /// <summary>
    /// Builds the answer to a call the state of the domain does not allow: a 409. The error guide names no code for it,
    /// so the body carries none.
    /// </summary>
    /// <returns>The response.</returns>
    private static HttpResponseMessage Conflict()
    {
        return Json(HttpStatusCode.Conflict, new JsonObject { ["message"] = "The state does not allow it." });
    }

    /// <summary>Builds the empty answer of a change that worked.</summary>
    /// <returns>The response.</returns>
    private static HttpResponseMessage NoContent()
    {
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    /// <summary>Reads a value out of a query string.</summary>
    /// <param name="query">The query string with its question mark, or an empty text.</param>
    /// <param name="key">The key.</param>
    /// <returns>The unescaped value, or an empty text.</returns>
    private static string QueryValue(string query, string key)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts[0] == key)
            {
                return parts.Length == 2 ? Uri.UnescapeDataString(parts[1]) : string.Empty;
            }
        }

        return string.Empty;
    }

    /// <summary>Formats a moment the way GoDaddy writes it.</summary>
    /// <param name="moment">The moment.</param>
    /// <returns>ISO 8601 text with milliseconds and a Z.</returns>
    private static string Iso(DateTimeOffset moment)
    {
        return moment.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads a request body as JSON.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The node, or an empty object when the body is empty.</returns>
    private static JsonNode ParseBody(string body)
    {
        return string.IsNullOrWhiteSpace(body) ? new JsonObject() : JsonNode.Parse(body) ?? new JsonObject();
    }

    /// <summary>Sends a request to the handler of its path.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <param name="uri">The address.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Route(RecordedRequest request, Uri uri)
    {
        var segments = uri.AbsolutePath.Trim('/').Split('/').Select(Uri.UnescapeDataString).ToArray();
        var method = request.Method;
        if (segments.Length == 2 && method == HttpMethod.Get)
        {
            return Domains(QueryValue(uri.Query, "limit"), QueryValue(uri.Query, "marker"));
        }

        if (segments.Length == 3 && method == HttpMethod.Get && segments[2] == "available")
        {
            return Availability(QueryValue(uri.Query, "domain"));
        }

        if (segments.Length == 3 && method == HttpMethod.Get && segments[2] == "suggest")
        {
            return Json(HttpStatusCode.OK, new JsonArray());
        }

        if (segments.Length == 3 && method == HttpMethod.Get && segments[2] == "agreements")
        {
            return Agreements(QueryValue(uri.Query, "privacy") == "true");
        }

        if (segments.Length == 3 && method == HttpMethod.Post && segments[2] == "purchase")
        {
            return Purchase(ParseBody(request.Body));
        }

        if (segments.Length == 4 && method == HttpMethod.Post && segments[3] == "transfer")
        {
            return Transfer(segments[2], ParseBody(request.Body));
        }

        if (segments.Length < 3 || !_domains.TryGetValue(segments[2], out var domain))
        {
            return Absent();
        }

        return RouteDomain(request, segments, domain);
    }

    /// <summary>Sends a request about one domain to its handler.</summary>
    /// <param name="request">The request as recorded.</param>
    /// <param name="segments">The unescaped segments of the path.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteDomain(RecordedRequest request, string[] segments, FakeDomain domain)
    {
        var name = segments[2];
        var method = request.Method;
        var rest = string.Join('/', segments.Skip(3));
        if (rest.Length == 0)
        {
            return method == HttpMethod.Get ? Detail(name, domain) : Patch(ParseBody(request.Body), domain);
        }

        switch (rest)
        {
            case "contacts" when method == HttpMethod.Patch:
                StoreContacts(domain, ParseBody(request.Body));
                return NoContent();
            case "renew" when method == HttpMethod.Post:
                domain.Expires = domain.Expires.AddYears((int?)ParseBody(request.Body)["period"] ?? 1);
                return Order();
            case "records":
                return method == HttpMethod.Get
                    ? Json(HttpStatusCode.OK, ReadRecords(_zones[name]))
                    : AppendRecords(name, ParseBody(request.Body));
            default:
                return RouteRecordSet(name, method, segments, request.Body);
        }
    }

    /// <summary>Handles the calls on one set of a zone.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="segments">The unescaped segments of the path.</param>
    /// <param name="body">The request body.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage RouteRecordSet(string name, HttpMethod method, string[] segments, string body)
    {
        if (segments.Length != 6 || segments[3] != "records")
        {
            return Absent();
        }

        var zone = _zones[name];
        var type = segments[4];
        var host = segments[5];
        if (method == HttpMethod.Get)
        {
            return Json(HttpStatusCode.OK, ReadRecords(zone.Where(record => InSet(record, type, host))));
        }

        zone.RemoveAll(record => InSet(record, type, host));
        if (method == HttpMethod.Put)
        {
            foreach (var item in ParseBody(body).AsArray())
            {
                zone.Add(new FakeRecord(
                    type,
                    host,
                    (string?)item?["data"] ?? string.Empty,
                    (int?)item?["ttl"] ?? 3600,
                    (int?)item?["priority"]));
            }
        }

        return NoContent();
    }

    /// <summary>Tells whether a record is in the set of a type and name; a name ignores case in a zone.</summary>
    /// <param name="record">The record.</param>
    /// <param name="type">The record type word.</param>
    /// <param name="host">The record name.</param>
    /// <returns>True when the record is in the set.</returns>
    private static bool InSet(FakeRecord record, string type, string host)
    {
        return record.Type == type && string.Equals(record.Name, host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Answers an availability check.</summary>
    /// <param name="name">The name asked about.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Availability(string name)
    {
        var free = !_domains.ContainsKey(name) && !TakenNames.Contains(name);
        return Json(
            HttpStatusCode.OK,
            new JsonObject { ["available"] = free, ["definitive"] = true, ["domain"] = name, ["currency"] = "USD" });
    }

    /// <summary>Answers an agreement list.</summary>
    /// <param name="privacy">Whether privacy was asked for.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Agreements(bool privacy)
    {
        var keys = new JsonArray(new JsonObject { ["agreementKey"] = "DNRA", ["title"] = "Registration agreement" });
        if (privacy)
        {
            keys.Add(new JsonObject { ["agreementKey"] = "DNPA", ["title"] = "Privacy agreement" });
        }

        return Json(HttpStatusCode.OK, keys);
    }

    /// <summary>Answers a registration or a transfer in.</summary>
    /// <param name="body">The request body.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Purchase(JsonNode body)
    {
        var name = (string?)body["domain"] ?? string.Empty;
        if (OutOfFunds)
        {
            return Error(HttpStatusCode.UnprocessableEntity, "NO_PAYMENT_PROFILE");
        }

        if (_domains.ContainsKey(name))
        {
            return Conflict();
        }

        if (TakenNames.Contains(name))
        {
            return Error(HttpStatusCode.UnprocessableEntity, "DOMAIN_NOT_AVAILABLE");
        }

        if (string.IsNullOrEmpty((string?)body["contactRegistrant"]?["nameFirst"]))
        {
            return Error(HttpStatusCode.UnprocessableEntity, "INVALID_BODY", "contactRegistrant.nameFirst");
        }

        var domain = new FakeDomain
        {
            Status = StatusOfNewDomain,
            Expires = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero).AddYears(((int?)body["period"] ?? 1) - 1),
            Privacy = (bool?)body["privacy"] ?? false,
            RenewAuto = (bool?)body["renewAuto"] ?? false,
            Registrant = body["contactRegistrant"]?.DeepClone(),
            Admin = body["contactAdmin"]?.DeepClone(),
            Technical = body["contactTech"]?.DeepClone(),
            Billing = body["contactBilling"]?.DeepClone(),
        };
        AddDomain(name, domain);
        return Order();
    }

    /// <summary>Answers an incoming transfer.</summary>
    /// <param name="name">The domain name from the path.</param>
    /// <param name="body">The request body.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Transfer(string name, JsonNode body)
    {
        if (_domains.ContainsKey(name))
        {
            return Conflict();
        }

        var domain = new FakeDomain
        {
            Status = "PENDING_TRANSFER_IN",
            Registrant = body["contactRegistrant"]?.DeepClone(),
            Admin = body["contactAdmin"]?.DeepClone(),
            Technical = body["contactTech"]?.DeepClone(),
            Billing = body["contactBilling"]?.DeepClone(),
        };
        AddDomain(name, domain);
        return Order();
    }

    /// <summary>Stores the four contacts a change of the contacts carries.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="body">The request body.</param>
    private static void StoreContacts(FakeDomain domain, JsonNode body)
    {
        domain.Registrant = body["contactRegistrant"]?.DeepClone();
        domain.Admin = body["contactAdmin"]?.DeepClone();
        domain.Technical = body["contactTech"]?.DeepClone();
        domain.Billing = body["contactBilling"]?.DeepClone();
    }

    /// <summary>Answers the list of the domains of the account, in the order of their names.</summary>
    /// <param name="limit">The most rows the page may hold, as the query wrote it.</param>
    /// <param name="marker">The last domain of the page before, which is not listed again, or an empty text.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Domains(string limit, string marker)
    {
        var rows = new JsonArray();
        var names = _domains.Keys
            .Where(name => marker.Length == 0 || string.CompareOrdinal(name, marker) > 0)
            .Order(StringComparer.Ordinal)
            .Take(int.Parse(limit, CultureInfo.InvariantCulture));
        foreach (var name in names)
        {
            var domain = _domains[name];
            rows.Add(new JsonObject
            {
                ["domain"] = name,
                ["status"] = domain.Status,
                ["expires"] = Iso(domain.Expires),
            });
        }

        return Json(HttpStatusCode.OK, rows);
    }

    /// <summary>Answers a read of one domain.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Detail(string name, FakeDomain domain)
    {
        var servers = new JsonArray();
        foreach (var server in domain.Nameservers)
        {
            servers.Add(server);
        }

        var detail = new JsonObject
        {
            ["domain"] = name,
            ["domainId"] = 1,
            ["status"] = domain.Status,
            ["expires"] = Iso(domain.Expires),
            ["renewAuto"] = domain.RenewAuto,
            ["privacy"] = domain.Privacy,
            ["locked"] = domain.Locked,
            ["nameServers"] = servers,
            ["authCode"] = domain.AuthCode,
            ["contactRegistrant"] = domain.Registrant?.DeepClone(),
            ["contactAdmin"] = domain.Admin?.DeepClone(),
            ["contactTech"] = domain.Technical?.DeepClone(),
            ["contactBilling"] = domain.Billing?.DeepClone(),
        };
        return Json(HttpStatusCode.OK, detail);
    }

    /// <summary>Applies a change to the settings of a domain.</summary>
    /// <param name="body">The request body.</param>
    /// <param name="domain">The domain.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage Patch(JsonNode body, FakeDomain domain)
    {
        domain.Locked = (bool?)body["locked"] ?? domain.Locked;
        domain.RenewAuto = (bool?)body["renewAuto"] ?? domain.RenewAuto;
        if (body["nameServers"] is JsonArray servers)
        {
            domain.Nameservers = servers.Select(server => (string?)server ?? string.Empty).ToList();
        }

        return NoContent();
    }

    /// <summary>Answers a purchase, a renewal or a transfer with a new order.</summary>
    /// <returns>The response.</returns>
    private HttpResponseMessage Order()
    {
        return Json(
            HttpStatusCode.OK,
            new JsonObject { ["orderId"] = _nextOrder++, ["itemCount"] = 1, ["total"] = 11990000 });
    }

    /// <summary>Writes records as GoDaddy lists them.</summary>
    /// <param name="source">The records.</param>
    /// <returns>The records in GoDaddy's shape.</returns>
    private static JsonArray ReadRecords(IEnumerable<FakeRecord> source)
    {
        var records = new JsonArray();
        foreach (var record in source)
        {
            var item = new JsonObject
            {
                ["type"] = record.Type,
                ["name"] = record.Name,
                ["data"] = record.Data,
                ["ttl"] = record.Ttl,
            };
            if (record.Priority is { } priority)
            {
                item["priority"] = priority;
            }

            records.Add(item);
        }

        return records;
    }

    /// <summary>Adds the records of a request to a zone.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="body">The request body: an array of records.</param>
    /// <returns>The response.</returns>
    private HttpResponseMessage AppendRecords(string name, JsonNode body)
    {
        foreach (var item in body.AsArray())
        {
            _zones[name].Add(new FakeRecord(
                (string?)item?["type"] ?? string.Empty,
                (string?)item?["name"] ?? string.Empty,
                (string?)item?["data"] ?? string.Empty,
                (int?)item?["ttl"] ?? 3600,
                (int?)item?["priority"]));
        }

        return NoContent();
    }
}
