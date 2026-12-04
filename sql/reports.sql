/* ============================================================
   TaskFlow — T-SQL reporting objects (SQL Server)
   Run after the API has created the database (TaskFlowDb).
   ============================================================ */
USE TaskFlowDb;
GO

/* ---------- View: tasks with project name and overdue flag ---------- */
CREATE OR ALTER VIEW dbo.vw_TaskDetails
AS
SELECT  t.Id,
        t.Title,
        p.Name            AS ProjectName,
        CASE t.Priority WHEN 1 THEN 'Low' WHEN 2 THEN 'Medium' WHEN 3 THEN 'High' WHEN 4 THEN 'Critical' END AS Priority,
        t.Priority        AS PriorityLevel,   -- numeric value for sorting (Critical = 4 is the highest)
        CASE t.Status   WHEN 0 THEN 'Todo' WHEN 1 THEN 'InProgress' WHEN 2 THEN 'Done' END            AS Status,
        t.DueDate,
        CAST(CASE WHEN t.Status <> 2 AND t.DueDate < SYSUTCDATETIME() THEN 1 ELSE 0 END AS BIT)          AS IsOverdue
FROM    dbo.Tasks    AS t
JOIN    dbo.Projects AS p ON p.Id = t.ProjectId;
GO

/* ---------- Stored procedure: project summary ---------- */
CREATE OR ALTER PROCEDURE dbo.usp_GetProjectSummary
    @ProjectId INT = NULL       -- NULL = all projects
AS
BEGIN
    SET NOCOUNT ON;

    SELECT  p.Id,
            p.Name,
            COUNT(t.Id)                                          AS TotalTasks,
            SUM(CASE WHEN t.Status = 2 THEN 1 ELSE 0 END)        AS DoneTasks,
            SUM(CASE WHEN t.Status <> 2 AND t.DueDate < SYSUTCDATETIME() THEN 1 ELSE 0 END) AS OverdueTasks,
            CAST(100.0 * SUM(CASE WHEN t.Status = 2 THEN 1 ELSE 0 END)
                 / NULLIF(COUNT(t.Id), 0) AS DECIMAL(5,1))       AS CompletionPercent
    FROM    dbo.Projects AS p
    LEFT JOIN dbo.Tasks  AS t ON t.ProjectId = p.Id
    WHERE   @ProjectId IS NULL OR p.Id = @ProjectId
    GROUP BY p.Id, p.Name
    ORDER BY CompletionPercent DESC;
END
GO

/* ---------- Window functions: rank tasks by priority inside each project ---------- */
SELECT  ProjectName,
        Title,
        Priority,
        DueDate,
        ROW_NUMBER() OVER (PARTITION BY ProjectName ORDER BY PriorityLevel DESC, DueDate) AS RankInProject
FROM    dbo.vw_TaskDetails
WHERE   Status <> 'Done';
GO

/* ---------- CTE: tasks completed per week ---------- */
WITH Completed AS
(
    -- ISO year: the year of the Thursday of that week (31 Dec can be week 1 of the next year)
    SELECT YEAR(DATEADD(DAY, 3 - (DATEPART(WEEKDAY, CompletedAt) + @@DATEFIRST + 5) % 7, CompletedAt)) AS [Year],
           DATEPART(ISO_WEEK, CompletedAt) AS [Week]
    FROM   dbo.Tasks
    WHERE  CompletedAt IS NOT NULL
)
SELECT [Year], [Week], COUNT(*) AS CompletedCount
FROM   Completed
GROUP BY [Year], [Week]
ORDER BY [Year], [Week];
GO

-- Usage:
-- EXEC dbo.usp_GetProjectSummary;
-- EXEC dbo.usp_GetProjectSummary @ProjectId = 1;
