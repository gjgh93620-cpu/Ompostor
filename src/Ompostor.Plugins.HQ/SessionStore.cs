using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Ompostor.Plugins.HQ
{
    public class SessionStore
    {
        private readonly HQConfig _config;
        private readonly ConcurrentDictionary<string, Session> _sessions = new();
        private readonly ConcurrentDictionary<string, DateTimeOffset> _failedLogins = new();

        public SessionStore(HQConfig config)
        {
            _config = config;
        }

        public string? Login(string username, string password)
        {
            if (!_config.Users.TryGetValue(username, out var configured))
            {
                return null;
            }

            var a = Encoding.UTF8.GetBytes(configured);
            var b = Encoding.UTF8.GetBytes(password);
            if (a.Length != b.Length || !CryptographicOperations.FixedTimeEquals(a, b))
            {
                return null;
            }

            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            var token = Convert.ToBase64String(bytes)
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');

            _sessions[token] = new Session(username, DateTimeOffset.UtcNow.AddHours(_config.SessionHours));
            return token;
        }

        public (bool Success, string User) Authenticate(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return (false, string.Empty);
            }

            if (_config.ApiKeys.Contains(token))
            {
                return (true, "api");
            }

            if (_sessions.TryGetValue(token, out var session))
            {
                if (session.Expires <= DateTimeOffset.UtcNow)
                {
                    _sessions.TryRemove(token, out _);
                    return (false, string.Empty);
                }

                return (true, session.User);
            }

            return (false, string.Empty);
        }

        public void Logout(string token)
        {
            _sessions.TryRemove(token, out _);
        }

        private record Session(string User, DateTimeOffset Expires);
    }
}
