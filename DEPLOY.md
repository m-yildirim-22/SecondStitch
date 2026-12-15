# SecondStitch auf Render Free mit Supabase Free

Render betreibt nur den ASP.NET-Core-Prozess. PostgreSQL speichert die Identity-Tabellen, Angebote, Warenkörbe, Bestellungen, Zahlungen, Wettbewerbe, Stimmen und Data-Protection-Schlüssel im Schema `secondstitch`. Die App verwendet weiterhin ASP.NET Core Identity. Supabase Auth wird nicht benötigt. Hochgeladene JPEGs liegen in Storage. In PostgreSQL stehen die dauerhaften öffentlichen Bild-URLs.

## 1. Supabase vorbereiten

1. Erstelle ein eigenes Free-Projekt, möglichst in der Nähe der Render-Region Frankfurt. Bewahre das Datenbankpasswort sicher auf.
2. Erstelle unter **Storage → New bucket** den öffentlichen Bucket `secondstitch`. Erlaube möglichst nur `image/jpeg`. Der Server prüft und konvertiert PNG/JPEG. Jeder mit der URL kann Bilder lesen, auch bei Entwürfen und archivierten Angeboten. Keine öffentlichen Schreib- oder Löschregeln anlegen. Nur öffentliche Produktbilder hochladen.
3. Kopiere unter **Connect → Session pooler** den IPv4-fähigen Host, Port 5432, Datenbanknamen und Benutzernamen inklusive Projektkennung. Verwende den Session-Pooler für EF-Migrationen und reguläre Anfragen. Die App begrenzt den lokalen Pool auf fünf Verbindungen.
4. Übernimm die Projekt-URL und unter **Settings → API Keys** einen serverseitigen Secret Key (`sb_secret_…`). Der Schlüssel hat weitreichende Rechte. Halte ihn aus Browser, Git, Logs und Docker-Buildargumenten heraus.
5. Lass das Schema `secondstitch` außerhalb der über die Data API freigegebenen Schemas. Die App benötigt die Data API nicht. Der Datenbankbenutzer muss das Schema und darin Tabellen anlegen und ändern dürfen. Für eine Live-Anwendung einen dedizierten Datenbankbenutzer verwenden.

## 2. Render einrichten

Wähle **New → Blueprint**, verbinde das GitHub-Repository `m-yildirim-22/SecondStitch` und wähle den Branch `work` mit der Datei `render.yaml`. Wenn Render nur den Standardbranch anbietet, nutze **New → Web Service** mit Branch `work`, Runtime **Docker**, Tarif **Free**, Root im Projektverzeichnis, Dockerfile `./Dockerfile` und Health Check `/healthz`.

Setze folgende Werte unter **Environment**. Der Blueprint fragt die ersten drei bei der Einrichtung ab.

| Variable | Wert |
|---|---|
| POSTGRES_CONNECTION | Npgsql-Zeichenfolge im unten angegebenen Format |
| SUPABASE_URL | Projekt-URL, z. B. `https://<projektkennung>.supabase.co` |
| SUPABASE_SECRET_KEY | Server-Schlüssel aus Supabase |
| SUPABASE_BUCKET | `secondstitch` |
| ASPNETCORE_ENVIRONMENT | `Production` |

```text
Host=<session-pooler-host>;Port=5432;Database=postgres;Username=postgres.<projektkennung>;Password="<datenbankpasswort>";SSL Mode=VerifyFull
```

Ersetze die Platzhalter durch die Werte unter **Connect**. Npgsql erwartet das tatsächliche Passwort ohne URL-Kodierung. Doppelte Anführungszeichen innerhalb des Passworts verdoppeln. Die App prüft in Produktion Zertifikat und Hostnamen. Falls eine eigene CA nötig ist, das offizielle CA-Zertifikat von Supabase als Render Secret File bereitstellen und `Root Certificate=/etc/secrets/supabase-ca.crt` an die Verbindungszeichenfolge anhängen. Keine TLS-Prüfung abschalten.

## 3. Start und Kontrolle

- Render stellt `PORT` bereit. Die App bindet diesen Port und wendet ausstehende Migrationen vor dem Start an. Bei fehlender Produktionskonfiguration bricht sie ab. Es gibt keinen automatischen Wechsel auf SQLite.
- Prüfe nach dem Deployment `/healthz` (HTTP 200), registriere ein Konto und lade ein öffentliches Testbild hoch. Starte den Dienst erneut und prüfe Anmeldung, Angebot und Bild. Verwende bei jedem Deployment dasselbe Supabase-Projekt und denselben Bucket. Der Health Check prüft den Prozess, keine laufende Storage-Verbindung.
- Standardmäßig werden keine Demo-Nutzer angelegt. Für einen ersten Administrator ein kontrolliertes Konto registrieren und über ein vertrauenswürdiges Identity-Verwaltungstool sowohl seine Identity-Rolle als auch `Member.Role` auf Admin setzen und den Security Stamp erneuern. Es gibt keine öffentliche Admin-Registrierung.
- Bestehende lokale SQLite-Inhalte und Bilder werden nicht automatisch importiert. Für Bestandsdaten ist ein separater Import inklusive Zuordnung der Bild-URLs nötig. Vor Schemaänderungen Datenbank und Storage separat sichern. Data-Protection-Schlüssel sind in PostgreSQL ohne zusätzliche anwendungsseitige Verschlüsselung gespeichert. Datenbankzugriff und Sicherungen entsprechend schützen.
- Render Free kann bei Inaktivität schlafen, Supabase Free kann Projekte pausieren und hat Speicherlimits. Ein pausiertes Projekt vor dem Neustart reaktivieren. Die App behält Demo-Zahlungen bei. Es werden keine echten Zahlungen ausgelöst.

## 4. Optionale Präsentation

1. Sobald die Version mit Demo-Seed auf Render verfügbar ist, öffne **Web Service → Environment**. Behalte `ASPNETCORE_ENVIRONMENT=Production` und alle bisherigen Supabase-Werte bei.
2. Setze `SeedDemoData` auf `true` und `DEMO_PASSWORD` auf ein eigenes, zufälliges Passwort mit mindestens acht Zeichen, Groß- und Kleinbuchstaben, Zahl und Sonderzeichen. Speichere beide Werte zusammen und starte den Dienst neu. Halte das Passwort privat.
3. Melde dich über **Sign in** mit `buyer@stitch.test` und diesem Passwort an. Prüfe **Designer Creations** und **Competitions → Borås Remade**. Die weiteren Konten stehen in der [Anmeldetabelle](README.md#optional-presentation-data). Bereits vorhandene Demo-Konten behalten ihr Passwort. Nutze nur erfundene Adressen.
4. Setze nach erfolgreicher Einrichtung `SeedDemoData` auf `false` und entferne `DEMO_PASSWORD` in derselben Änderung. Die Inhalte bleiben in PostgreSQL und die Konten bleiben nutzbar. Zum Sperren der Konten die Administration verwenden. Das Abschalten des Seeds entfernt keine Daten.

Wenn die Demo trotz **Live** fehlt, suche in den Render-Logs nach `Demo initialization rolled back`. Bei einer Identity-Ablehnung bleibt die Website erreichbar. Der gesamte Demo-Durchlauf wird zurückgerollt. Die Meldung nennt den Schritt und die Fehlercodes. Bei `PasswordRequiresUpper` fehlt ein Großbuchstabe von A bis Z, bei `PasswordRequiresNonAlphanumeric` ein Sonderzeichen. Korrigiere in diesem Fall `DEMO_PASSWORD` und starte mit aktiviertem Seed erneut. Bei `role assignment` prüfe die Rollenzuweisung.

Die Abstimmung läuft ab dem ersten Einrichten 180 Tage. Der Seed erzeugt weder Stimmen noch Bestellungen. Die Bilder liegen statisch im Docker-Image. Für die Demo ist keine Änderung am Supabase-Bucket nötig.

## Tests und Migrationen

Lokal bleibt `Development` ohne POSTGRES_CONNECTION bei SQLite und lokalen Uploads. Der optionale PostgreSQL-Test nutzt ausschließlich `TEST_POSTGRES_CONNECTION` für einen isolierten Testcluster mit CREATEDB-Recht. Er legt eine temporäre Datenbank an und entfernt sie nach dem Test. Keine Produktionsdatenbank für Tests verwenden. Die Storage-Tests simulieren die HTTP-Antworten.

```bash
dotnet tool restore
dotnet test Tests/Tests.csproj
dotnet ef migrations has-pending-model-changes --context Store
dotnet ef migrations has-pending-model-changes --context PostgresStore
docker build -t secondstitch .
```

Für neue Modelländerungen beide Migrationsreihen separat fortführen. Die PostgreSQL-Migrationen liegen unter `Migrations/Postgres`.
