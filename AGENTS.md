# Ekipzen

Ekipzen, küçük işletmelerin izin, puantaj ve özlük evrakını ay boyunca toplayıp ay sonunda
mali müşavire Luca'ya aktarılabilir biçimde teslim etmesini sağlayan bir **ay sonu personel
kapanışı** ürünüdür. Bu depo, ürünün yeni projesidir (Aralık 2026).

Eski geniş kapsamlı kod `https://github.com/MuhammetSaitAkgunes/Ekipzen-arsiv.git` deposundadır.
Arşiv **yalnız parça alınacak bir kaynaktır**: korunmaz, bu depoya bağımlılık taşımaz.

## Kapsam kuralları

- Kapsam: firma yetkilisi, çalışan ve mali müşavir rolleri; izin, istisnayla puantaj, ödemeler
  ve kesintiler, özlük arşivi, ay sonu kapanışı, Luca Excel çıktıları, müşavir portföyü.
- Kapsam dışı (eklenmez): işe alım, risk/analitik, aksiyon merkezi, İK rehberi, bordro hesabı ve
  pusula, ayrılış finansal hesabı, uyum modülü, abonelik tahsilatı, ekip yöneticisi rolü,
  SMS/WhatsApp, PDKS. Bordro kontrol modu ileride arşivden hasat edilir.
- `HasatKalintisiYokTests` kapsam dışı modül adlarının kodda kalmasını engeller; testi
  gevşetmek yerine kodu düzeltin.

## Hasat kuralı

Arşivden alınan her dosya okunarak yeniden yazılır ya da kopyalanıp temizlenir. Kapsam dışı
modüllere referans kalmaz. Dosya **testiyle birlikte** alınır; testi olmayan koda en az bir test
yazılır. Commit mesajında kaynak belirtilir (`hasat: Ekipzen-arsiv@f05fcc2 <yol>`).

## Teknik sabitler

- .NET 10 (`backend/global.json`), `TreatWarningsAsErrors=true`.
- Lisans tavanı: MediatR 12.x, FluentAssertions 7.x. QuestPDF, Mapster, AutoMapper, MassTransit
  eklenmez (`PaketLisansTavaniTests`). Yeni üçüncü taraf paket yalnız ücretsiz lisansla eklenir.
- SQL Server uyumluluk düzeyi 150 (Turhost MSSQL 2019); CI 2019 imajıyla koşar.
- Kiracı başına veritabanı; paylaşılan veritabanı yoktur. Uygulama veritabanı **oluşturmaz ve
  silmez**: kiracı DB'si dışarıda (panel, test fikstürü, geliştirme betiği) açılır, uygulama
  doğrulayıp kurar. Her kiracı tablosunda `TenantId` ve global query filter zorunludur.
- Kiracıyı operatör açar; self-servis kayıt yoktur.

# Repository Workflow

- Keep local work in small, reviewable commits and regularly compare it with the `ekipzen`
  GitHub remote.
- After a development batch is complete and verified, request one explicit approval for the
  reported synchronization batch. That single approval may cover the named feature-branch push,
  merge into the named target branch, and target-branch push.
- Before requesting batch approval, report the exact source/target refs, commits, changed files,
  verification results, and all Git operations that the approval will authorize.
- Do not expand an approved batch to additional commits, branches, tags, or remotes.
- Never force-push or rewrite shared history unless the user explicitly approves that exact
  destructive operation.
- The default branch is `master`. The remote is named `ekipzen` and points to
  `https://github.com/MuhammetSaitAkgunes/Ekipzen.git`.

# Project Memory

- MCP server: `msa_project_memory`, project key `ekipzen` — always pass `project="ekipzen"`.
- **Memory entries written before December 2026 describe the archived codebase.** Treat them as
  history of `Ekipzen-arsiv`, not as current behavior. Verify against this repository's source.
- Registered canonical checkout must be updated by the user to this repository's root
  (`C:\Users\Lenovo\OneDrive\Masaüstü\Projeler\Pixmod Base Folder\Ekipzen`). Until it is, do not
  call `knowledge_write` / `knowledge_update`.
- Use a narrow `knowledge_search` first, `knowledge_get` only for relevant results; never bulk
  read. Write only durable knowledge (architecture invariants, business rules, contracts,
  deployment invariants, verified known issues) with accurate `source_files`.
- Never write memory from a Git worktree; if the MCP rejects a workspace, report it instead of
  bypassing it.
