using Npgsql;

namespace FleetCheck.Infrastructure.Persistence;

/// <summary>
/// Accepts the connection string in either of the two formats PostgreSQL hosts give out, and returns
/// Npgsql's keyword format.
/// </summary>
public static class PostgresConnectionString
{
    /// <summary>
    /// Returns <paramref name="value"/> in Npgsql's keyword format (<c>Host=…;Username=…</c>).
    /// A <c>postgres://</c> or <c>postgresql://</c> URL (libpq URI format, which Neon gives out) is
    /// converted; anything else is assumed to be keyword format already and returned unchanged.
    /// </summary>
    /// <remarks>
    /// Error messages name the part that is wrong but never include the value, because the value
    /// contains the password and errors end up in logs.
    /// </remarks>
    public static string ToNpgsql(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("ConnectionStrings:Default is not set.");
        }

        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
        {
            throw new FormatException("The PostgreSQL connection URL is not valid.");
        }

        var builder = new NpgsqlConnectionStringBuilder { Host = uri.Host };

        // Port -1 means none was given; Npgsql's default is PostgreSQL's 5432, the same as libpq's.
        if (uri.Port > 0)
        {
            builder.Port = uri.Port;
        }

        var database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        if (database.Length > 0)
        {
            builder.Database = database;
        }

        // User info stays percent-encoded in a URL (a password may contain '@', ':' or '/'),
        // so it is split at the first ':' and then decoded.
        if (uri.UserInfo.Length > 0)
        {
            var separator = uri.UserInfo.IndexOf(':', StringComparison.Ordinal);
            builder.Username = Uri.UnescapeDataString(separator < 0 ? uri.UserInfo : uri.UserInfo[..separator]);
            if (separator >= 0)
            {
                builder.Password = Uri.UnescapeDataString(uri.UserInfo[(separator + 1)..]);
            }
        }

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            var name = Uri.UnescapeDataString(equals < 0 ? pair : pair[..equals]);
            var setting = equals < 0 ? string.Empty : Uri.UnescapeDataString(pair[(equals + 1)..]);

            // Only the parameters Neon puts in its URLs are mapped. Any other one fails rather than
            // being dropped, because dropping it could quietly weaken the connection (e.g. TLS).
            switch (name)
            {
                case "sslmode":
                    builder.SslMode = setting switch
                    {
                        "disable" => SslMode.Disable,
                        "allow" => SslMode.Allow,
                        "prefer" => SslMode.Prefer,
                        "require" => SslMode.Require,
                        "verify-ca" => SslMode.VerifyCA,
                        "verify-full" => SslMode.VerifyFull,
                        _ => throw new FormatException("The PostgreSQL connection URL has an unsupported sslmode value."),
                    };
                    break;
                case "channel_binding":
                    builder.ChannelBinding = setting switch
                    {
                        "disable" => ChannelBinding.Disable,
                        "prefer" => ChannelBinding.Prefer,
                        "require" => ChannelBinding.Require,
                        _ => throw new FormatException("The PostgreSQL connection URL has an unsupported channel_binding value."),
                    };
                    break;
                default:
                    throw new FormatException($"The PostgreSQL connection URL has an unsupported parameter '{name}'.");
            }
        }

        return builder.ConnectionString;
    }
}
