# Record charges, never take them

`apply` writes the charges to a table and stops there. It does not contact a payment provider or change any subscription. Working out a fair amount and moving money fail in different ways, and keeping them apart leaves time to find a mistake after `apply` and before any payment is taken. Whatever takes the payments needs its own protection against charging twice, because a rule in this database cannot protect a card.
