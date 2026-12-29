/*
    GarminConnectionList
    The Garmin connection of an account, or every connection when no account is given. The key comes encrypted.
*/
CREATE PROCEDURE [dbo].[GarminConnectionList]
    @UserUniqueID UNIQUEIDENTIFIER = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

    SELECT u.[UserUniqueID], g.[KeyCipher], g.[KeyHint], g.[ConnectedOn], g.[ExpiresOn], g.[LastSyncAt], g.[LastSummary],
           g.[KeyRefused], g.[WatchSync], g.[HistoryNext]
    FROM [dbo].[GarminConnection] g
    INNER JOIN [dbo].[User] u ON u.[UserID] = g.[UserID]
    WHERE @UserUniqueID IS NULL OR u.[UserUniqueID] = @UserUniqueID
    ORDER BY g.[LastSyncAt];
END
