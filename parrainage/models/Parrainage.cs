namespace parrainage.models
{
    public class Parrainage
    {
        public int Id { get; set; }
        public int parrain_id { get; set; }
        public int invité_id { get; set; }
        public int cagnotte_id { get; set; }
        public DateTime date_parrainage { get; set; } = DateTime.UtcNow;
    }
}
