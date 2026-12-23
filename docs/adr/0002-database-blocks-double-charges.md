# The database blocks double charges

One database holds one closing. `apply` saves inside one transaction that first locks the Charges table, and refuses if any charge is already there. The lock matters: without it, two people applying at the same moment would both see an empty table. A refusal or a crash saves nothing.

Behind that, the table's primary key is the subscription and the due date, so SQL Server refuses a second charge for the same subscription and due date even if the C# is wrong.

The lock makes a second `apply` wait for the first to finish. That would be too slow for a table written to all day, but this one is written once.
