CREATE TABLE [dbo].[GarminConnection]
(
    [UserID]      BIGINT          NOT NULL,
    [KeyCipher]   NVARCHAR (MAX)  NOT NULL,
    [KeyHint]     NVARCHAR (8)    NOT NULL,
    [ConnectedOn] DATE            NOT NULL,
    [ExpiresOn]   DATE            NOT NULL,
    [LastSyncAt]  DATETIME2 (0)   NULL,
    [LastSummary] NVARCHAR (200)  NOT NULL CONSTRAINT [DF_GarminConnection_LastSummary] DEFAULT (N''),
    [KeyRefused]  BIT             NOT NULL CONSTRAINT [DF_GarminConnection_KeyRefused] DEFAULT (0),
    [WatchSync]   NVARCHAR (40)   NOT NULL CONSTRAINT [DF_GarminConnection_WatchSync] DEFAULT (N''),
    [HistoryNext] DATE            NULL,
    CONSTRAINT [PK_GarminConnection] PRIMARY KEY CLUSTERED ([UserID] ASC),
    CONSTRAINT [FK_GarminConnection_User] FOREIGN KEY ([UserID]) REFERENCES [dbo].[User] ([UserID]) ON DELETE CASCADE
);
GO

EXECUTE sp_addextendedproperty @name = N'MS_Description', @value = N'An account''s Garmin connection: its personal API key, encrypted (AES-256-GCM) with a key this database alone can''t give, and how far reading it has got.',
    @level0type = N'SCHEMA', @level0name = N'dbo', @level1type = N'TABLE', @level1name = N'GarminConnection';
