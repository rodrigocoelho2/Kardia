/*
    GarminConnectionSave
    Saves a new Garmin connection. When the account already has one only the key changes: its history and last sync stay.
*/
CREATE PROCEDURE [dbo].[GarminConnectionSave]
    @UserUniqueID UNIQUEIDENTIFIER,
    @KeyCipher    NVARCHAR (MAX),
    @KeyHint      NVARCHAR (8),
    @ConnectedOn  DATE,
    @ExpiresOn    DATE,
    @HistoryNext  DATE
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @UserID BIGINT = (SELECT [UserID] FROM [dbo].[User] WHERE [UserUniqueID] = @UserUniqueID);
    IF @UserID IS NULL RETURN;

    BEGIN TRANSACTION;

    UPDATE [dbo].[GarminConnection] WITH (UPDLOCK, HOLDLOCK)
    SET [KeyCipher] = @KeyCipher, [KeyHint] = @KeyHint, [ExpiresOn] = @ExpiresOn, [KeyRefused] = 0
    WHERE [UserID] = @UserID;

    IF @@ROWCOUNT = 0
        INSERT INTO [dbo].[GarminConnection] ([UserID], [KeyCipher], [KeyHint], [ConnectedOn], [ExpiresOn], [HistoryNext])
        VALUES (@UserID, @KeyCipher, @KeyHint, @ConnectedOn, @ExpiresOn, @HistoryNext);

    COMMIT TRANSACTION;
END
