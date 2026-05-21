using TenderAI.Core.Entities;

namespace TenderAI.Core.Constants
{
    public static class PlanLimits
    {
        public const int FreeDailyChatLimit = 5;
        public const int FreeSearchProfileLimit = 1;
        public const int ProSearchProfileLimit = 10;

        public static bool HasActivePro(User? user)
        {
            return user?.IsPro == true
                && (!user.ProExpiresAt.HasValue || user.ProExpiresAt.Value > DateTime.UtcNow);
        }
    }
}
