using Microsoft.EntityFrameworkCore;
using TenderAI.Core.Entities;

namespace TenderAI.Infrastructure.Jobs
{
    public static class DeepAnalysisEligibility
    {
        public static IQueryable<Tender> WhereActiveForDeepAnalysis(
            this IQueryable<Tender> query,
            DateTime nowUtc)
        {
            return query.Where(t =>
                (t.Stage == null
                    || (!EF.Functions.ILike(t.Stage, "%заверш%")
                        && !EF.Functions.ILike(t.Stage, "%отмен%")
                        && !EF.Functions.ILike(t.Stage, "%комис%")
                        && !EF.Functions.ILike(t.Stage, "%итог%")))
                && ((t.TenderProcedure != null
                        && t.TenderProcedure.ApplicationDeadline != null
                        && t.TenderProcedure.ApplicationDeadline >= nowUtc)
                    || ((t.TenderProcedure == null
                            || t.TenderProcedure.ApplicationDeadline == null)
                        && t.Stage != null
                        && (EF.Functions.ILike(t.Stage, "%подач%")
                            || EF.Functions.ILike(t.Stage, "%прием%")
                            || EF.Functions.ILike(t.Stage, "%приём%"))
                        && EF.Functions.ILike(t.Stage, "%заяв%"))));
        }

        public static IQueryable<TenderScore> WhereTenderActiveForDeepAnalysis(
            this IQueryable<TenderScore> query,
            DateTime nowUtc)
        {
            return query.Where(s =>
                s.Tender != null
                && (s.Tender.Stage == null
                    || (!EF.Functions.ILike(s.Tender.Stage, "%заверш%")
                        && !EF.Functions.ILike(s.Tender.Stage, "%отмен%")
                        && !EF.Functions.ILike(s.Tender.Stage, "%комис%")
                        && !EF.Functions.ILike(s.Tender.Stage, "%итог%")))
                && ((s.Tender.TenderProcedure != null
                        && s.Tender.TenderProcedure.ApplicationDeadline != null
                        && s.Tender.TenderProcedure.ApplicationDeadline >= nowUtc)
                    || ((s.Tender.TenderProcedure == null
                            || s.Tender.TenderProcedure.ApplicationDeadline == null)
                        && s.Tender.Stage != null
                        && (EF.Functions.ILike(s.Tender.Stage, "%подач%")
                            || EF.Functions.ILike(s.Tender.Stage, "%прием%")
                            || EF.Functions.ILike(s.Tender.Stage, "%приём%"))
                        && EF.Functions.ILike(s.Tender.Stage, "%заяв%"))));
        }

        public static bool IsActiveForDeepAnalysis(Tender tender, DateTime nowUtc)
        {
            if (IsClosedStage(tender.Stage)) return false;

            var deadline = tender.TenderProcedure?.ApplicationDeadline;
            if (deadline.HasValue) return deadline.Value >= nowUtc;

            return IsApplicationStage(tender.Stage);
        }

        private static bool IsClosedStage(string? stage)
        {
            var normalized = Normalize(stage);
            if (normalized.Length == 0) return false;

            return normalized.Contains("заверш")
                || normalized.Contains("отмен")
                || normalized.Contains("комис")
                || normalized.Contains("итог");
        }

        private static bool IsApplicationStage(string? stage)
        {
            var normalized = Normalize(stage);
            if (normalized.Length == 0) return false;

            return normalized.Contains("заяв")
                && (normalized.Contains("подач")
                    || normalized.Contains("прием")
                    || normalized.Contains("приём"));
        }

        private static string Normalize(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim().ToLowerInvariant().Replace('ё', 'е');
        }
    }
}
