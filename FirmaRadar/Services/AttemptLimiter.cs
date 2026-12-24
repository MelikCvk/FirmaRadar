using System.Collections.Concurrent;

namespace FirmaRadar.Services
{
    /// <summary>Şifre denemelerini ve toplu kayıtları sınırlar (bellekte, uygulama yeniden başlayınca sıfırlanır).</summary>
    public class AttemptLimiter
    {
        private sealed record Counter(int Count, DateTime Until);

        private readonly ConcurrentDictionary<string, Counter> _counters = new();

        public bool IsBlocked(string key, int max) =>
            _counters.TryGetValue(key, out var c) && c.Until > DateTime.UtcNow && c.Count >= max;

        public void Hit(string key, TimeSpan window)
        {
            var now = DateTime.UtcNow;

            if (_counters.Count > 10_000)
                foreach (var old in _counters.Where(x => x.Value.Until <= now).ToList())
                    _counters.TryRemove(old);

            _counters.AddOrUpdate(key, _ => new Counter(1, now + window),
                (_, c) => c.Until <= now ? new Counter(1, now + window) : c with { Count = c.Count + 1 });
        }

        public void Reset(string key) => _counters.TryRemove(key, out _);
    }
}
