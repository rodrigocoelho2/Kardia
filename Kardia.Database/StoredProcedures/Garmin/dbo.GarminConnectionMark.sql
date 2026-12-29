/*
    GarminConnectionMark
    Records how reading Garmin went. Only for the key that was read: a new key saved meanwhile starts clean.
*/
CREATE PROCEDURE [dbo].[GarminConnectionMark]
    @UserUniqueID UNIQUEIDENTIFIER,
    @KeyCipher    NVARCHAR (MAX),
    @LastSyncAt   DATETIME2 (0),
    @LastSummary  NVARCHAR (200),
    @KeyRefused   BIT,
    @WatchSync    NVARCHAR (40),
    @HistoryNext  DATE
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE g
    SET g.[LastSyncAt] = @LastSyncAt, g.[LastSummary] = ISNULL(@LastSummary, N''), g.[KeyRefused] = @KeyRefused,
        g.[WatchSync] = ISNULL(@WatchSync, N''), g.[HistoryNext] = @HistoryNext
    FROM [dbo].[GarminConnection] g
    INNER JOIN [dbo].[User] u ON u.[UserID] = g.[UserID]
    WHERE u.[UserUniqueID] = @UserUniqueID AND g.[KeyCipher] = @KeyCipher;
END
