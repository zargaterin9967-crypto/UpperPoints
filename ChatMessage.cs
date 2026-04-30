public class ChatMessage
{
    public int Id { get; set; }
    public string User { get; set; }
    public string Text { get; set; }
    public string Time { get; set; }
    public bool IsCurrentUser { get; set; }
}