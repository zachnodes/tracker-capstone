namespace melee_tracker_capstone.DTOs
{
    public class ReplaySummary
    {
        public Guid Id { get; set; }
        public int? StageId { get; set; }
        public DateTime? PlayedAt { get; set; }
        public int? LastFrame { get; set; }
        public DateTime UploadedAt { get; set; }
    }
}
