# Ağaç Tabanlı Dosya-Klasör Yönetim Sistemi

C# ile yazılmış, iki kişilik bir ekip projesidir. Klasör ve dosyaları bellekte bir **ağaç** (n'li ağaç) olarak tutan bir konsol uygulamasıdır. `mkdir`, `cd`, `mv`, `cp`, `find` gibi komutlarla ağaç üzerinde gezilir ve düzenleme yapılır; ağaç JSON dosyasına kaydedilip geri yüklenebilir.

Komutlar bilgisayardaki gerçek dosyaları değiştirmez. Yalnızca `save` bir JSON dosyası yazar; `load` ve `import` ise diskten sadece okur.

## Ekip

| Üye | Ad Soyad | GitHub | Sorumlu olduğu dosyalar |
|---|---|---|---|
| 1. Üye (depo sahibi) | Elzem Altıokka | [@Elzemaltiokka](https://github.com/Elzemaltiokka) | `Node.cs`, `FileSystemTree.cs` |
| 2. Üye | Zumral | [@Zumral](https://github.com/Zumral) | `Program.cs` |

## Çalıştırma

- **Gereksinim:** .NET 10 SDK. Bilgisayarda .NET 8 varsa `DosyaYonetimi.csproj` içindeki `TargetFramework` değeri `net8.0` yapılabilir.
- **Visual Studio:** `DosyaYonetimi.slnx` dosyasını açın ve **F5** ile çalıştırın.
- **Komut satırı:** `dotnet run --project DosyaYonetimi/DosyaYonetimi`

Program açılınca `demo` yazarak örnek bir ağaç oluşturabilir, `tree` ile görebilirsiniz:

```
/> demo
Örnek ağaç oluşturuldu. 'tree' ile görebilirsiniz.
/> tree
/
├── Belgeler/
│   ├── Is/
│   │   └── cv.txt (21 B)
│   └── Okul/
│       ├── Matematik/
│       │   └── formuller.txt (15 B)
│       └── VeriYapilari/
│           ├── notlar.txt (35 B)
│           └── odev.txt (41 B)
├── Indirilenler/
├── Muzik/
│   └── liste.txt (21 B)
├── Resimler/
│   └── Tatil2025/
│       ├── dag.jpg (3 KB)
│       └── deniz.jpg (2 KB)
└── benioku.txt (44 B)
9 klasör, 8 dosya
```

## Komutlar

| Grup | Komutlar |
|---|---|
| Oluşturma ve gezinme | `mkdir [-p]`, `touch`, `cd`, `pwd`, `ls` |
| Düzenleme | `rm [-f]`, `rename`, `mv`, `cp`, `write`, `append`, `cat` |
| Dolaşma ve arama | `tree`, `dfs`, `postorder`, `bfs`, `find` (`*` ve `?` joker karakterleriyle) |
| Bilgi | `info`, `du`, `stats` |
| Kaydetme ve içe aktarma | `save`, `load`, `import` |
| Diğer | `demo`, `clear`, `help`, `exit` |

Her komutun kullanımı için programda `help` yazın. Boşluklu isimler tırnak içine alınır: `mkdir "Okul Notları"`

## Veri yapısı konularının koddaki karşılığı

| Konu | Koddaki yeri |
|---|---|
| Ağaç düğümü | `Node`: her düğüm ebeveynini (`Parent`) ve sıralı çocuk listesini (`Children`) tutar |
| Derinlik öncelikli dolaşma (pre-order) | `PreOrder`: yığın (`Stack`) ile; `tree` komutunun çizimi ise özyinelemeli |
| Sonra-sıra dolaşma (post-order) | `PostOrder`: özyinelemeli |
| Genişlik öncelikli dolaşma (BFS) | `LevelOrder`: kuyruk (`Queue`) ile seviye seviye |
| Özyinelemeli hesaplar | `GetSize` (toplam boyut), `Height` (yükseklik), `DeepCopy` (alt ağaç kopyası), `FullPath` (tam yol) |
| Döngü önleme | `IsAncestorOf`: bir klasörün kendi alt klasörüne taşınmasını veya kopyalanmasını engeller |
| Kaydetme ve yükleme | `Save`, `ReadTreeFile`: ağaç JSON'a çevrilir, okunurken doğrulanır |

## Test senaryoları

`test_senaryolari.txt`, başlıca komutları ve hatalı girişleri deneyen hazır bir komut listesidir. Komut İstemi (cmd), Linux veya macOS'ta şöyle çalıştırılır:

```
dotnet run --project DosyaYonetimi/DosyaYonetimi < DosyaYonetimi/DosyaYonetimi/test_senaryolari.txt
```

## Proje yapısı

```
DosyaYonetimi.slnx
DosyaYonetimi/
└── DosyaYonetimi/
    ├── DosyaYonetimi.csproj
    ├── Program.cs              Komut satırı arayüzü ve komutlar
    ├── FileSystemTree.cs       Ağaç işlemleri, dolaşma, JSON, içe aktarma
    ├── Node.cs                 Düğüm sınıfı
    └── test_senaryolari.txt    Test komutları
```
