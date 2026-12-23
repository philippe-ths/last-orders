# Count whole days, not seconds

A period that ends by the closing day is charged at full price. When a period runs past it, the charge is the price multiplied by the days left, divided by the days in the period. The days left run from the due date to the closing day, counting both. Counting seconds up to an exact closing moment would be finer, but it needs a time zone, and it gives answers a member cannot check. Whole days can be checked with a calendar, and clock changes cannot move an amount. The cost is that an amount can differ from a calculation in seconds by up to about one day's price.

The result is rounded once, at the end, to the nearest penny with halves going up. C# rounds halves to the nearest even digit unless told otherwise, so the rule is written out in the code.
