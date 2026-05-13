using System.Collections.Concurrent;


namespace SessionManagement
{
    public enum SessionState
    {
        Active,
        Expired,
        Terminated
    }

    public class UserSession
    {
        public string UserId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivity { get; set; }
        public SessionState State { get; set; }
    }

    public sealed class SessionManager
    {
        private static readonly Lazy<SessionManager> instance = new Lazy<SessionManager>(() => new SessionManager());
        private readonly ConcurrentDictionary<string, UserSession> sessions;
        private readonly Timer cleanupTimer;

        public static SessionManager Instance => instance.Value;

        private SessionManager()
        {
            sessions = new ConcurrentDictionary<string, UserSession>();
            cleanupTimer = new Timer(_ => CleanupInactiveSessions(TimeSpan.FromMinutes(30)), null, TimeSpan.Zero, TimeSpan.FromMinutes(5));
        }

        public void RegisterSession(string userId)
        {
            var session = new UserSession
            {
                UserId = userId,
                CreatedAt = DateTime.Now,
                LastActivity = DateTime.Now,
                State = SessionState.Active
            };

            sessions.AddOrUpdate(userId, session, (key, oldValue) => session);
        }

        public void TerminateSession(string userId)
        {
            if (sessions.TryGetValue(userId, out var session))
            {
                session.State = SessionState.Terminated;
                session.LastActivity = DateTime.Now;
            }
        }

        public void TouchSession(string userId)
        {
            if (sessions.TryGetValue(userId, out var session) && session.State == SessionState.Active)
            {
                session.LastActivity = DateTime.Now;
            }
        }

        public SessionState GetSessionState(string userId)
        {
            if (sessions.TryGetValue(userId, out var session))
            {
                return session.State;
            }

            return SessionState.Expired;
        }

        public void CleanupInactiveSessions(TimeSpan timeout)
        {
            var now = DateTime.Now;

            foreach (var pair in sessions)
            {
                var session = pair.Value;

                if (session.State == SessionState.Active && now - session.LastActivity > timeout)
                {
                    session.State = SessionState.Expired;
                    sessions.TryRemove(pair.Key, out _);
                }
            }
        }

        public List<UserSession> GetAllSessions()
        {
            return sessions.Values.ToList();
        }
    }

    public class AuthMiddleware
    {
        public void ProcessRequest(string userId)
        {
            var manager = SessionManager.Instance;

            if (manager.GetSessionState(userId) == SessionState.Active)
            {
                manager.TouchSession(userId);
            }
            else
            {
                manager.RegisterSession(userId);
            }
        }
    }

    internal class Program
    {
        static async Task SimulateUser(string userId)
        {
            var middleware = new AuthMiddleware();

            middleware.ProcessRequest(userId);
            await Task.Delay(1000);

            SessionManager.Instance.TouchSession(userId);
            await Task.Delay(1000);

            Console.WriteLine($"{userId}: {SessionManager.Instance.GetSessionState(userId)}");
        }

        static async Task Main(string[] args)
        {
            var tasks = new List<Task>
            {
                SimulateUser("user1"),
                SimulateUser("user2"),
                SimulateUser("user3")
            };

            await Task.WhenAll(tasks);

            SessionManager.Instance.TerminateSession("user2");

            foreach (var session in SessionManager.Instance.GetAllSessions())
            {
                Console.WriteLine($"User: {session.UserId}");
                Console.WriteLine($"State: {session.State}");
                Console.WriteLine($"Created: {session.CreatedAt}");
                Console.WriteLine($"Last Activity: {session.LastActivity}");
                Console.WriteLine();
            }

            Console.ReadLine();
        }
    }
}
