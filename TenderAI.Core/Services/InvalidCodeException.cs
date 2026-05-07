namespace TenderAI.Core.Services
{
    public class InvalidCodeException : Exception
    {
        public string Reason { get; }
        public int? AttemptsLeft { get; }

        public InvalidCodeException(string reason, int? attemptsLeft)
            : base(reason)
        {
            Reason = reason;
            AttemptsLeft = attemptsLeft;
        }
    }
}
