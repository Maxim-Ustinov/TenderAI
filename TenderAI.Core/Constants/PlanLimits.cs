using TenderAI.Core.Entities;

namespace TenderAI.Core.Constants
{
    public static class PlanLimits
    {
        public const int FreeDailyChatLimit = 5;
        public const int FreeSearchProfileLimit = 1;
        public const int ProSearchProfileLimit = 10;

        // Регионы в фильтрах профиля поиска (ParsedParams.regionCodes).
        // Free может выбрать только 1 регион — это вынуждает Free-юзеров
        // покупать Pro для агрегации тендеров по нескольким областям.
        public const int FreeRegionCodesLimit = 1;

        public static bool HasActivePro(User? user)
        {
            return user?.IsPro == true
                && (!user.ProExpiresAt.HasValue || user.ProExpiresAt.Value > DateTime.UtcNow);
        }
    }
}
