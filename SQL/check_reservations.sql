-- Read-only consistency check. Empty result means no discrepancy was found.
-- Run against the selected InternetApteka database.
WITH Expected AS (
 SELECT a.StockId,SUM(a.Quantity) AS Reserved
 FROM dbo.Raspredelenie a
 JOIN dbo.PoziciyaZayavki i ON i.Id=a.ItemId
 JOIN dbo.Zayavka z ON z.Id=i.ReservationId
 WHERE z.Status IN (N'Новая',N'Подтверждена',N'Готова к выдаче')
 GROUP BY a.StockId
)
SELECT s.Id,s.OnHand,s.Reserved,COALESCE(e.Reserved,0) AS ExpectedReserved
FROM dbo.Ostatok s LEFT JOIN Expected e ON e.StockId=s.Id
WHERE s.Reserved<>COALESCE(e.Reserved,0)
   OR s.Reserved<0 OR s.OnHand<s.Reserved;
