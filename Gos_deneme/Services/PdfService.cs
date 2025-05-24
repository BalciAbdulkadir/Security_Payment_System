using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Collections.Generic;
using System.IO;

namespace Gos_deneme.Services
{
    public class PdfService
    {
        public byte[] PdfOlustur(string baslik, List<SiparisSatiri> siparisSatirlari)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Margin(30);
                    page.Size(PageSizes.A4);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(12));

                    page.Header()
                        .Text(baslik)
                        .SemiBold().FontSize(20).FontColor(Colors.Blue.Medium);

                    page.Content()
                        .Table(table =>
                        {
                            // Kolon sayısı ve genişlikleri
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1);  // Sipariş Numarası
                                columns.RelativeColumn(2);  // Müşteri Numarası
                                columns.RelativeColumn(1);  // Satıcı Numarası
                                columns.RelativeColumn(3);  // Ürün Adı
                                columns.RelativeColumn(2);  // Durum
                                columns.RelativeColumn(2);  // Alışveriş Tarihi
                                columns.RelativeColumn(2);  // Fiyat
                            });

                            // Tablo başlığı
                            table.Header(header =>
                            {
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Müşteri No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Satıcı No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ürün Adı");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Durum");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Alışveriş Tarihi");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Fiyat");
                            });

                            // Satırlar
                            foreach (var satir in siparisSatirlari)
                            {
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.MusteriID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SaticiID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).Text(satir.UrunAdi ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisDurum ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisTarihi ?? "-");
                                table.Cell().Element(CellStyle).AlignRight().Text(satir.Fiyat.HasValue ? $"{satir.Fiyat.Value:C2}" : "-");
                            }

                            // Hücre stili fonksiyonu
                            static IContainer CellStyle(IContainer container)
                            {
                                return container
                                    .PaddingVertical(5)
                                    .PaddingHorizontal(3)
                                    .BorderBottom(1)
                                    .BorderColor(Colors.Grey.Lighten2);
                            }
                        });
                });
            });

            using var stream = new MemoryStream();
            document.GeneratePdf(stream);
            return stream.ToArray();
        }
        public byte[] TumSiparislerPdfOlustur(string baslik, List<SiparisGenelSatiri> siparisler)
        {
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Margin(30);
                    page.Size(PageSizes.A4);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(12));

                    page.Header()
                        .Text(baslik)
                        .SemiBold().FontSize(20).FontColor(Colors.Blue.Medium);

                    page.Content()
                        .Table(table =>
                        {
                            // Kolon sayısı ve genişlikleri
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1);  // SiparisID
                                columns.RelativeColumn(1);  // MusteriID
                                columns.RelativeColumn(1);  // SaticiID
                                columns.RelativeColumn(2);  // SiparisDurumu
                                columns.RelativeColumn(2);  // OdemeDurumu
                                columns.RelativeColumn(2);  // OdemeTutar
                            });

                            // Başlıklar
                            table.Header(header =>
                            {
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Müşteri No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Satıcı No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş Durumu");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ödeme Durumu");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ödeme Tutarı");
                            });

                            // Satırlar
                            foreach (var satir in siparisler)
                            {
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.MusteriID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SaticiID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisDurumu ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.OdemeDurumu ?? "-");
                                table.Cell().Element(CellStyle).AlignRight().Text($"{satir.OdemeTutar:C2}");
                            }

                            static IContainer CellStyle(IContainer container)
                            {
                                return container
                                    .PaddingVertical(5)
                                    .PaddingHorizontal(3)
                                    .BorderBottom(1)
                                    .BorderColor(Colors.Grey.Lighten2);
                            }
                        });
                });
            });

            using var stream = new MemoryStream();
            document.GeneratePdf(stream);
            return stream.ToArray();
        }
    }

    public class SiparisSatiri
    {
        public int? SiparisID { get; set; }
        public int? MusteriID { get; set; }
        public int? SaticiID { get; set; }
        public string? UrunAdi { get; set; }
        public string? SiparisDurum { get; set; }
        public string? SiparisTarihi { get; set; }
        public decimal? Fiyat { get; set; }
    }
    public class SiparisGenelSatiri
    {
        public int? SiparisID { get; set; }
        public int? MusteriID { get; set; }
        public int? SaticiID { get; set; }
        public string? SiparisDurumu { get; set; }
        public string? OdemeDurumu { get; set; }
        public decimal OdemeTutar { get; set; }
    }
}
