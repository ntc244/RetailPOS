using System.Collections.Concurrent;

namespace RetailPOS.Api.Services;

public interface ITokenRevocationService
{
    void Revoke(string jti, DateTimeOffset expiresAtUtc);
    bool IsRevoked(string jti);
}

public sealed class InMemoryTokenRevocationService : ITokenRevocationService
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revokedTokens = new(StringComparer.Ordinal);

    public void Revoke(string jti, DateTimeOffset expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        CleanupExpired();
        _revokedTokens[jti] = expiresAtUtc;
    }

    public bool IsRevoked(string jti)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return false;
        }

        if (_revokedTokens.TryGetValue(jti, out var expiresAt))
        {
            if (expiresAt <= DateTimeOffset.UtcNow)
            {
                _revokedTokens.TryRemove(jti, out _);
                return false;
            }

            return true;
        }

        return false;
    }

    private void CleanupExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in _revokedTokens)
        {
            if (entry.Value <= now)
            {
                _revokedTokens.TryRemove(entry.Key, out _);
            }
        }
    }
}