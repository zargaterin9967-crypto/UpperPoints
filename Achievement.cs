namespace WpfApp2
{
    public class Achievement
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public int RequiredBalance { get; set; }
        public bool IsUnlocked { get; set; }
        public string IconKind { get; set; } // Например "Crown", "Star"
        public int CurrentBalance { get; set; }
        public double Progress => CurrentBalance >= RequiredBalance ? 1.0 : (double)CurrentBalance / RequiredBalance;
    }
}