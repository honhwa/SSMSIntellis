-- SPIKE-002 check S2: both statements below must show a red error squiggle within about 5 seconds.
-- Line 4: syntax error squiggle under SELEC. Line 5: squiggle under dbo.NoSuchTable (needs a connected query window).

SELEC 1;
SELECT * FROM dbo.NoSuchTable;
