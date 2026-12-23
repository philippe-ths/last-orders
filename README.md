# Last Orders

A command-line tool that works out and records what each member is charged when a subscription plan closes.

A plan shuts on 31 December. A member next due on the 5th should pay for 27 days, not a month. A member next due on the 31st should pay nothing. Last Orders works this out for everyone, shows you the list, and records those charges once you agree.

## What it prints

```
Closing day: 2026-12-31

Charges
1  Alice Turner   2026-12-01  £24.00  31 of 31 days at £24.00 a month
2  Ben Hughes     2026-12-05  £20.90  27 of 31 days at £24.00 a month
3  Chloe Walker   2026-12-14   £9.87  18 of 31 days at £17.00 a month
6  Farid Khan     2026-10-31  £24.00  30 of 30 days at £24.00 a month
6  Farid Khan     2026-11-30  £24.00  31 of 31 days at £24.00 a month

No charge
4  Daniel Reed    Due on the closing day
5  Erin Clarke    Yearly subscriptions are not charged
7  Grace Bennett  Next due after the closing day
8  Harry Morris   Comes to less than half a penny

Number of charges: 5
Total: £102.77
Confirmation code: 041fe1e8

To record these charges, run:
dotnet run --project src/LastOrders -- apply --close 2026-12-31 --confirm 041fe1e8
```

All members are invented.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Docker, on a computer with an Intel or AMD processor. Microsoft does not support its SQL Server image on ARM, which includes Apple Silicon Macs. Starting it accepts Microsoft's licence for SQL Server, linked from the [image's page](https://hub.docker.com/r/microsoft/mssql-server).

Start SQL Server and load the sample members:

```bash
docker compose run --rm setup
```

See what everyone would be charged. This changes nothing:

```bash
dotnet run --project src/LastOrders -- preview --close 2026-12-31
```

Record those charges, using the code from the preview:

```bash
dotnet run --project src/LastOrders -- apply --close 2026-12-31 --confirm 041fe1e8
```

Run that last command again and it refuses: `Charges are already recorded. Nothing was saved.`

To see what was recorded:

```bash
docker compose exec db /opt/mssql-tools18/bin/sqlcmd -C -U sa -d LastOrders -Q "SELECT * FROM Charges"
```

To start over, `docker compose down -v` deletes the local database, recorded charges included.

To use another SQL Server, put its connection string in `LAST_ORDERS_CONNECTION`. It needs the tables in `db/schema.sql`.

Exit codes: 0 worked, 1 refused or failed, 2 wrong command.

## The rules

1. Monthly payments carry on until the plan closes.
2. The last one covers only the days left, to the nearest penny. The closing day counts as a day.
3. There is no charge if only the closing day is left, and no yearly renewals.
4. `preview` changes nothing. `apply` saves exactly what the preview showed.
5. Running `apply` twice never charges anyone twice.

The confirmation code is what holds rule 4. It is worked out from everything the preview lists: the closing day, the charges, the members with no charge and why, the count and the total. If any line changes after the preview, so does the code, and the old one is refused. Two different lists could share a code by chance, but the odds are about one in four billion.

[`GLOSSARY.md`](GLOSSARY.md) says exactly what each word means here.

## Why it works this way

- [Count whole days, not seconds](docs/adr/0001-count-whole-days.md)
- [The database blocks double charges](docs/adr/0002-database-blocks-double-charges.md)
- [Plain SQL, not Entity Framework](docs/adr/0003-plain-sql-not-entity-framework.md)
- [Record charges, never take them](docs/adr/0004-record-charges-never-take-them.md)

## Tests

```bash
docker compose up -d --wait db
dotnet test
```

The tests use a real SQL Server and make their own temporary database, so they never touch the sample members or recorded charges. They also run on every push.

## Limits

- It records charges. It never takes money.
- One database holds one plan and one closing. There is no undo.
- Yearly renewals are always skipped. That is fair when the closing day is weeks away. With a closing day many months away, those members would get a long stretch for free.
- Prices are in pounds.

## Background

The rules come from preparing a real plan closure, first handled in PHP. Last Orders was built in December 2026 and is its author's first C# project.
