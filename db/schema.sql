CREATE TABLE Subscriptions (
    Id int NOT NULL CONSTRAINT PK_Subscriptions PRIMARY KEY,
    Member nvarchar(100) NOT NULL,
    Price decimal(10,2) NOT NULL CONSTRAINT CK_Subscriptions_Price CHECK (Price > 0),
    BillingInterval varchar(7) NOT NULL CONSTRAINT CK_Subscriptions_BillingInterval CHECK (BillingInterval IN ('Monthly', 'Yearly')),
    NextDueDate date NOT NULL,
    BillingDay tinyint NULL CONSTRAINT CK_Subscriptions_BillingDay CHECK (BillingDay BETWEEN 1 AND 31),
    CONSTRAINT CK_Subscriptions_DueDateMatchesBillingDay CHECK (
        (BillingInterval = 'Yearly' AND BillingDay IS NULL)
        OR (BillingInterval = 'Monthly' AND BillingDay IS NOT NULL
            AND (DAY(NextDueDate) = BillingDay
                OR (DAY(NextDueDate) < BillingDay AND DAY(DATEADD(day, 1, NextDueDate)) = 1)))
    )
);

CREATE TABLE Charges (
    SubscriptionId int NOT NULL CONSTRAINT FK_Charges_Subscriptions REFERENCES Subscriptions (Id),
    DueDate date NOT NULL,
    Amount decimal(10,2) NOT NULL CONSTRAINT CK_Charges_Amount CHECK (Amount > 0),
    CONSTRAINT PK_Charges PRIMARY KEY (SubscriptionId, DueDate)
);
