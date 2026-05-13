using System.Collections.Concurrent;

namespace VaccinationCenter.Services
{
	public class LoginAttemptService
	{
		private readonly ConcurrentDictionary<string, int> _failedAttempts = new();
		private readonly ConcurrentDictionary<string, DateTime> _blockedUntil = new();
		private readonly ConcurrentDictionary<string, DateTime> _firstAttemptTime = new();
		private readonly ILogger<LoginAttemptService> _logger;

		private const int MaxAttempts = 5;
		private const int BlockDurationMinutes = 15;
		private const int AttemptWindowMinutes = 30;

		public LoginAttemptService(ILogger<LoginAttemptService> logger)
		{
			_logger = logger;
		}

		public void LoginFailed(string ip)
		{
			var now = DateTime.UtcNow;

			if (!_firstAttemptTime.TryGetValue(ip, out var first) ||
				(now - first).TotalMinutes > AttemptWindowMinutes)
			{
				_firstAttemptTime[ip] = now;
				_failedAttempts[ip] = 1;
				return;
			}

			var count = _failedAttempts.AddOrUpdate(ip, 1, (_, c) => c + 1);
			_logger.LogWarning("Échec login IP {Ip} — tentative {Count}/{Max}", ip, count, MaxAttempts);

			if (count >= MaxAttempts)
			{
				_blockedUntil[ip] = now.AddMinutes(BlockDurationMinutes);
				_logger.LogError("BLOCAGE IP {Ip} pour {Min} minutes", ip, BlockDurationMinutes);
			}
		}

		public bool IsBlocked(string ip)
		{
			if (!_blockedUntil.TryGetValue(ip, out var until)) return false;
			if (DateTime.UtcNow < until) return true;
			Unblock(ip);
			return false;
		}

		public void LoginSucceeded(string ip)
		{
			_blockedUntil.TryRemove(ip, out _);
			_failedAttempts.TryRemove(ip, out _);
			_firstAttemptTime.TryRemove(ip, out _);
		}

		public void Unblock(string ip)
		{
			_blockedUntil.TryRemove(ip, out _);
			_failedAttempts.TryRemove(ip, out _);
			_firstAttemptTime.TryRemove(ip, out _);
		}

		public long GetBlockTimeRemainingMinutes(string ip)
		{
			if (!_blockedUntil.TryGetValue(ip, out var until)) return 0;
			return Math.Max(0, (long)(until - DateTime.UtcNow).TotalMinutes);
		}
	}
}