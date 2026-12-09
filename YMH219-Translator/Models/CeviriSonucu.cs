using System;
using System.Collections.Generic;

namespace YMH219_Translator.Models
{
    public class CeviriSonucu
    {
        public string KaynakMetin { get; set; } = string.Empty;
        public string CevrilenMetin { get; set; } = string.Empty;
        public DilSecenegi KaynakDil { get; set; } = null!;
        public DilSecenegi HedefDil { get; set; } = null!;
        public List<SozlukEslesmesi> Alternatifler { get; set; } = new();
        public DateTime Tarih { get; set; } = DateTime.Now;

        public string OzetMetin =>
            $"[{KaynakDil.Kod.ToUpperInvariant()} → {HedefDil.Kod.ToUpperInvariant()}] {KaynakMetin} = {CevrilenMetin}";
    }
}