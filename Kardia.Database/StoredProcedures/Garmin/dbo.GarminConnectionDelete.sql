/*
    GarminConnectionDelete
    Forgets an account's Garmin connection, key included. The days already in stay.
*/
CREATE PROCEDURE [dbo].[GarminConnectionDelete]
    @UserUniqueID UNIQUEIDENTIFIER
AS
BEGIN
    SET NOCOUNT ON;

    DELETE g
    FROM [dbo].[GarminConnection] g
    INNER JOIN [dbo].[User] u ON u.[UserID] = g.[UserID]
    WHERE u.[UserUniqueID] = @UserUniqueID;
END
