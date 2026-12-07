--/*
--Post-deployment script
--*/

-- FLP-2068 Backfill TrainingCode/TrainingCourseVersion from episode to learning. (todo delete this and drop legacy columns [TrainingCode], [TrainingCourseVersion] from ApprenticeshipEpisode once all environments have migrated data to ApprenticeshipLearning)
-- Assumes 1:1 Apprenticeship -> Episode relationship
IF COL_LENGTH('[dbo].[ApprenticeshipLearning]', 'TrainingCode') IS NOT NULL
   AND COL_LENGTH('[dbo].[ApprenticeshipEpisode]', 'TrainingCode') IS NOT NULL
BEGIN
	UPDATE [al]
	SET [al].[TrainingCode] = [ae].[TrainingCode],
		[al].[TrainingCourseVersion] = [ae].[TrainingCourseVersion]
	FROM [dbo].[ApprenticeshipLearning] AS [al]
	INNER JOIN [dbo].[ApprenticeshipEpisode] AS [ae]
	ON [ae].[LearningKey] = [al].[Key]
	WHERE [al].[TrainingCode] = ''
END

-- FLP-2178 hiring grant backfill: add a second to the date of birth so each learner's next SLD submission reaches Earnings. Remove after the 10.2 release.
UPDATE [l]
SET [l].[DateOfBirth] = DATEADD(SECOND, 1, [l].[DateOfBirth])
FROM [dbo].[Learner] AS [l]
WHERE CAST([l].[DateOfBirth] AS TIME) = '00:00:00'
  AND EXISTS (
      SELECT 1
      FROM [dbo].[ApprenticeshipLearning] AS [al]
      INNER JOIN [dbo].[ApprenticeshipEpisode] AS [ae] ON [ae].[LearningKey] = [al].[Key]
      WHERE [al].[LearnerKey] = [l].[Key]
        AND [ae].[IsApproved] = 1
        AND [ae].[IsRemoved] = 0
        AND [ae].[IsDeleted] = 0
        AND (SELECT MIN([ep].[StartDate]) FROM [dbo].[EpisodePrice] AS [ep] WHERE [ep].[EpisodeKey] = [ae].[Key]) >= '2026-10-01'
  )
