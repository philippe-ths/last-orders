# Last Orders

Works out and records what each member is charged when a subscription plan closes.

## Language

**Plan**:
The product being closed. Every **Subscription** belongs to it.

**Closing day**:
The last day the **Plan** runs. Members have access for all of it, so a **Charge** that covers it counts it as a day.
_Avoid_: cutoff, end date, expiry

**Subscription**:
One member's agreement to pay a fixed price every month or every year.
_Avoid_: membership

**Due date**:
A day on which a **Subscription** is normally charged.
_Avoid_: renewal date, billing date

**Billing day**:
The day of the month a monthly **Subscription** is charged, from 1 to 31. In a shorter month the **Due date** is that month's last day.

**Period**:
The days one **Charge** covers: from its **Due date** up to, but not including, the next one.

**Charge**:
An amount recorded against a **Subscription** for one **Due date**. No money moves.
_Avoid_: payment, invoice, order

**Final charge**:
The last **Charge** before the **Plan** closes. If its **Period** would run past the **Closing day**, it covers only the days from its **Due date** to the **Closing day**, counting both. Otherwise it is at full price, like any earlier **Charge**.
_Avoid_: pro-rata, partial payment

**Preview**:
The list of every **Charge** the closing would make, and every **Subscription** that gets none, with the reason. Changes nothing.
_Avoid_: dry run

**Confirmation code**:
A short code worked out from everything a **Preview** lists. A change to any of it is practically certain to change the code.

**Apply**:
Record the **Charges** from a **Preview**, all of them or none.
_Avoid_: commit, run, execute
