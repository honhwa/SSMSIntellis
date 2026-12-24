# Metadata test databases (META-002)
Throwaway DBs, names start with `IntelisMeta_`. Scripts touch nothing else, need no server-level rights beyond CREATE/DROP DATABASE.

Run order (sqlcmd, Windows auth, `-b` stops on error):
1. `sqlcmd -E -S localhost -b -i setup-testdbs.sql` : creates Aw, 100k (about 2-4 min), RO. Re-runnable.
2. `sqlcmd -E -S "localhost\SQL2025" -b -i setup-testdbs.sql` : also creates 100k; skip the 100k tests there (only Aw + RO used).
3. Run META-003 tests, then `sqlcmd -E -S <server> -b -i teardown-testdbs.sql`.

Servers: `localhost` = Aw + 100k + RO; `localhost\SQL2025` = Aw + RO.
Env vars for META-003 tests: `INTELIS_SQL_TESTS=1`, `INTELIS_SQL_SERVERS=localhost;localhost\SQL2025`.
`expected-counts.tsv` (tab separated, `#` = comment) lists counts for user objects; Aw values are for SQL 2017+ (2016 deltas in comments).
