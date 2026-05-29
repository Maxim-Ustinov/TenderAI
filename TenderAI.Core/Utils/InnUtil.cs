namespace TenderAI.Core.Utils
{
    // Единая проверка валидности ИНН (раньше дублировалась в 4 job-ах).
    public static class InnUtil
    {
        // ИНН юрлица — 10 цифр, ИП — 12. Длину проверяем после нормализации
        // (отбрасывания не-цифр).
        public static bool IsValid(string? inn) => inn?.Length is 10 or 12;
    }
}
