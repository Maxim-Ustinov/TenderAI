namespace TenderAI.Core.Entities
{
    public class EmailVerificationCode
    {
        public Guid Id { get; set; }
        public string Email { get; set; } = null!;
        public string CodeHash { get; set; } = null!;
        public DateTime ExpiresAt { get; set; }
        public int AttemptsLeft { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
