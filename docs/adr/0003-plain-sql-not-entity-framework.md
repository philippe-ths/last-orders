# Plain SQL, not Entity Framework

The app reads two small tables and writes one. It uses Microsoft's SQL Server driver with the SQL written out, rather than Entity Framework or Dapper. A handful of short statements do not repay a mapping layer, and the table lock that stops double charges is plain to see in the SQL. With more tables, or a schema that kept changing, Entity Framework and its migrations would be the better choice.
