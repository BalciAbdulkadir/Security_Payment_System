using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Collections.Generic;
using System.IO;

namespace Gos_deneme.Services
{
    // QuestPDF kütüphanesini kullanarak PDF raporları oluşturan servis.
    public class PdfService
    {
        // Belirli bir siparişin detaylarını içeren bir PDF oluşturur.
        public byte[] PdfOlustur(string baslik, List<SiparisSatiri> siparisSatirlari)
        {
            // PDF dökümanını oluşturmaya başlar.
            var document = Document.Create(container =>
            {
                // Dökümana yeni bir sayfa ekler ve ayarlarını yapar.
                container.Page(page =>
                {
                    // Sayfa kenar boşlukları, boyutu ve rengi gibi temel ayarlar.
                    page.Margin(30);
                    page.Size(PageSizes.A4);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(12));

                    // Sayfanın en üstünde (Header) görünecek olan başlığı ayarlar.
                    page.Header()
                        .Text(baslik)
                        .SemiBold().FontSize(20).FontColor(Colors.Blue.Medium);

                    // Sayfanın ana içeriğini (Content) oluşturur.
                    page.Content()
                        .Table(table => // İçeriği bir tablo formatında düzenler.
                        {
                            // Tablonun kolonlarını ve göreceli genişliklerini tanımlar.
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1); // Sipariş No
                                columns.RelativeColumn(2); // Müşteri No
                                columns.RelativeColumn(1); // Satıcı No
                                columns.RelativeColumn(3); // Ürün Adı
                                columns.RelativeColumn(2); // Durum
                                columns.RelativeColumn(2); // Alışveriş Tarihi
                                columns.RelativeColumn(2); // Fiyat
                            });

                            // Tablonun başlık satırını (Header) oluşturur.
                            table.Header(header =>
                            {
                                // Her bir başlık hücresine stil uygular ve metnini yazar.
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Müşteri No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Satıcı No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ürün Adı");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Durum");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Alışveriş Tarihi");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Fiyat");
                            });

                            // Dışarıdan gelen sipariş listesindeki her bir satır için tabloya yeni bir hücre ekler.
                            foreach (var satir in siparisSatirlari)
                            {
                                // Null olabilecek değerler için '?? "-"' kullanarak hata oluşmasını engeller.
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.MusteriID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SaticiID?.ToString() ?? "-");
                                table.Cell().Element(CellStyle).Text(satir.UrunAdi ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisDurum ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisTarihi ?? "-");
                                // Fiyatı, yerel para birimi formatında (örn: ₺123,45) yazar.
                                table.Cell().Element(CellStyle).AlignRight().Text(satir.Fiyat.HasValue ? $"{satir.Fiyat.Value:C2}" : "-");
                            }

                            // Tüm tablo hücreleri için ortak bir stil tanımlayan yerel fonksiyon.
                            // Bu, kod tekrarını önler ve tutarlı bir görünüm sağlar.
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

            // Oluşturulan PDF dökümanını bir byte dizisine çevirir.
            // Bu byte dizisi, controller tarafından dosya olarak indirilebilir.
            return document.GeneratePdf();
        }

        // Tüm siparişleri içeren genel bir özet PDF'i oluşturur.
        public byte[] TumSiparislerPdfOlustur(string baslik, List<SiparisGenelSatiri> siparisler)
        {
            // Bu metodun yapısı, yukarıdaki PdfOlustur metoduyla neredeyse aynıdır,
            // sadece farklı bir veri listesi ve tablo yapısı kullanır.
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
                            // Genel rapor için kolon tanımlamaları.
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(1); // SiparisID
                                columns.RelativeColumn(1); // MusteriID
                                columns.RelativeColumn(1); // SaticiID
                                columns.RelativeColumn(2); // SiparisDurumu
                                columns.RelativeColumn(2); // OdemeDurumu
                                columns.RelativeColumn(2); // OdemeTutar
                            });

                            // Genel rapor için başlık satırı.
                            table.Header(header =>
                            {
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Müşteri No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Satıcı No");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Sipariş Durumu");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ödeme Durumu");
                                header.Cell().Element(CellStyle).AlignCenter().Text("Ödeme Tutarı");
                            });

                            // Gelen listedeki her bir sipariş için tabloya yeni satır ekler.
                            foreach (var satir in siparisler)
                            {
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.MusteriID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SaticiID.ToString());
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.SiparisDurumu ?? "-");
                                table.Cell().Element(CellStyle).AlignCenter().Text(satir.OdemeDurumu ?? "-");
                                table.Cell().Element(CellStyle).AlignRight().Text($"{satir.OdemeTutar:C2}");
                            }

                            // Ortak hücre stili.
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

            // Oluşturulan PDF'i byte dizisi olarak döndürür.
            return document.GeneratePdf();
        }
    }

    // Tek bir siparişin detaylı PDF raporu için kullanılan veri modeli.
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

    // Tüm siparişlerin genel PDF raporu için kullanılan veri modeli.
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