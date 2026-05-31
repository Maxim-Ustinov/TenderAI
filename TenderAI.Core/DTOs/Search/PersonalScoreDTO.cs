namespace TenderAI.Core.DTOs
{
    public class PersonalScoreDTO
    {
        public Guid TenderId { get; set; }
        public int WinChance { get; set; }
        public string Reasoning { get; set; } = string.Empty;
    }
}
