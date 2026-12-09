namespace YMH219_Translator.Models
{
    public class DilSecenegi
    {
        public string Ad { get; set; } = string.Empty;
        public string Kod { get; set; } = string.Empty;
        public string KulturKodu { get; set; } = string.Empty;

        public DilSecenegi(string ad, string kod, string kulturKodu)
        {
            Ad = ad;
            Kod = kod;
            KulturKodu = kulturKodu;
        }

        public override string ToString() => $"{Ad} ({Kod.ToUpperInvariant()})";
    }
}