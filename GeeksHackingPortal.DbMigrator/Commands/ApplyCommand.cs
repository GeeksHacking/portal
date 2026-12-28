using ConsoleAppFramework;
using GeeksHackingPortal.Api.Data;
using GeeksHackingPortal.Api.Entities;
using GeeksHackingPortal.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SqlSugar;

namespace GeeksHackingPortal.DbMigrator.Commands;

public class ApplyCommand(
    ILogger<ApplyCommand> logger,
    ISqlSugarClient sql,
    OpenIddictDbContext openIddictDbContext
)
{
    /// <summary>
    /// Apply pending SqlSugar schema changes after diff review.
    /// </summary>
    /// <param name="allowDestructive">Allow column deletions when applying schema changes, and drop leftover SqlSugar TempDiff tables.</param>
    /// <param name="seedDevelopmentTemplate">Seed the development template data after applying schema changes.</param>
    /// <param name="cancellationToken"></param>
    [Command("apply")]
    public async Task Apply(
        bool allowDestructive = false,
        bool seedDevelopmentTemplate = false,
        CancellationToken cancellationToken = default
    )
    {
        logger.LogInformation(
            "Applying pending database schema changes. AllowDestructive: {AllowDestructive}; SeedDevelopmentTemplate: {SeedDevelopmentTemplate}",
            allowDestructive,
            seedDevelopmentTemplate
        );

        // A legacy row has no source for its UID or claim time. MySQL can silently
        // populate new NOT NULL columns with defaults, even on a single-row table.
        if (sql.DbMaintenance.IsAnyTable(nameof(NfcTag), false)
            && (!sql.DbMaintenance.IsAnyColumn(nameof(NfcTag), nameof(NfcTag.Uid), false)
                || !sql.DbMaintenance.IsAnyColumn(nameof(NfcTag), nameof(NfcTag.ClaimedAt), false))
            && sql.Queryable<NfcTag>().Any())
        {
            throw new InvalidOperationException(
                "NfcTag contains legacy rows without ownership data. Review them before applying the schema."
            );
        }

        logger.LogInformation("Applying pending OpenIddict database migrations.");
        await openIddictDbContext.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("OpenIddict database migrations were applied.");

        cancellationToken.ThrowIfCancellationRequested();
        SchemaDiffTempTableCleaner.CleanUp(sql, logger, allowDestructive);
        var report = SchemaDifferenceInspector.Inspect(sql);
        logger.LogInformation(
            "Collected SqlSugar schema differences for {EntityCount} entities.",
            report.EntityTypes.Count
        );

        SchemaDifferenceLogger.Write(logger, report);

        if (report.HasDifferences)
        {
            if (report.HasDestructiveChanges && !allowDestructive)
            {
                logger.LogWarning(
                    "Destructive database changes were detected and --allow-destructive was not supplied."
                );

                throw new InvalidOperationException(
                    "Destructive database changes detected. Review the diff and rerun with --allow-destructive after approval."
                );
            }

            cancellationToken.ThrowIfCancellationRequested();
            sql.CodeFirst.InitTables(report.EntityTypes.ToArray());
            logger.LogInformation("Database schema changes were applied.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        // SqlSugar's column diff can be clean even when a partial migration left
        // out the unique key that serializes claims. A composite key is insufficient.
        var uniqueUid = sql.Ado.GetInt("""
            SELECT COUNT(*) FROM (
                SELECT INDEX_NAME FROM INFORMATION_SCHEMA.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'NfcTag' AND NON_UNIQUE = 0
                GROUP BY INDEX_NAME
                HAVING COUNT(*) = 1 AND MAX(COLUMN_NAME) = 'Uid' AND MAX(SUB_PART) IS NULL
            ) AS uid_keys
            """);
        if (uniqueUid == 0)
            throw new InvalidOperationException("NfcTag requires a unique index on the full Uid column.");

        // Older writers timestamped before acquiring the UID lock. Establish a
        // conservative lower bound at cutover without changing their public timestamp.
        sql.Ado.ExecuteCommand("""
            UPDATE NfcTag SET VerifiedFrom = UTC_TIMESTAMP(6)
            WHERE VerifiedFrom IS NULL AND ClaimedAt <= UTC_TIMESTAMP(6)
            """);

        BackfillActivities(sql, logger, cancellationToken);

        if (seedDevelopmentTemplate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogInformation("Applying development template seed.");
            SeedDevelopmentTemplate(sql, logger);
        }
    }

    private static void VerifyActivityBackfillComplete(ISqlSugarClient sql, ILogger logger)
    {
        if (!sql.DbMaintenance.IsAnyTable(nameof(Activity), false))
        {
            throw new InvalidOperationException(
                "Activity backfill verification failed because the Activity table does not exist."
            );
        }

        var missingHackathonActivities = 0;
        if (sql.DbMaintenance.IsAnyTable(nameof(Hackathon), false))
        {
            missingHackathonActivities = sql.Queryable<Hackathon>()
                .Where(hackathon =>
                    !SqlFunc.Subqueryable<Activity>()
                        .Where(activity =>
                            activity.Id == hackathon.Id && activity.Kind == ActivityKind.Hackathon
                        )
                        .Any()
                )
                .Count();
        }

        var missingWorkshopActivities = 0;
        if (sql.DbMaintenance.IsAnyTable(nameof(Workshop), false))
        {
            missingWorkshopActivities = sql.Queryable<Workshop>()
                .Where(workshop =>
                    !SqlFunc.Subqueryable<Activity>()
                        .Where(activity =>
                            activity.Id == workshop.Id
                            && activity.Kind == ActivityKind.HackathonWorkshop
                        )
                        .Any()
                )
                .Count();
        }

        if (missingHackathonActivities > 0 || missingWorkshopActivities > 0)
        {
            throw new InvalidOperationException(
                $"Activity backfill verification failed. Missing Activity rows: Hackathon={missingHackathonActivities}, Workshop={missingWorkshopActivities}."
            );
        }

        logger.LogInformation("Activity backfill verification passed.");
    }

    private static void BackfillActivities(
        ISqlSugarClient sql,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!sql.DbMaintenance.IsAnyTable(nameof(Activity), false))
        {
            logger.LogInformation("Skipping activity backfill because the Activity table does not exist.");
            return;
        }

        BackfillHackathonActivities(sql, logger, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        BackfillWorkshopActivities(sql, logger, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        BackfillActivityRegistrations(sql, logger, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        BackfillActivityOrganizers(sql, logger, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        VerifyActivityBackfillComplete(sql, logger);
    }

    private static void BackfillHackathonActivities(
        ISqlSugarClient sql,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!sql.DbMaintenance.IsAnyTable(nameof(Hackathon), false))
        {
            logger.LogInformation("Skipping hackathon activity backfill because the Hackathon table does not exist.");
            return;
        }

        var activities = sql.Queryable<Hackathon>()
            .Where(hackathon =>
                !SqlFunc.Subqueryable<Activity>().Where(activity => activity.Id == hackathon.Id).Any()
            )
            .Select(hackathon => new Activity
            {
                Id = hackathon.Id,
                Kind = ActivityKind.Hackathon,
                Title = hackathon.LegacyName ?? string.Empty,
                Description = hackathon.LegacyDescription ?? string.Empty,
                Location = hackathon.LegacyVenue ?? string.Empty,
                StartTime = hackathon.LegacyEventStartDate,
                EndTime = hackathon.LegacyEventEndDate,
                IsPublished = hackathon.LegacyIsPublished,
            })
            .ToList();

        cancellationToken.ThrowIfCancellationRequested();

        if (activities.Count == 0)
        {
            logger.LogInformation("No hackathon activities needed backfilling.");
            return;
        }

        sql.Insertable(activities).ExecuteCommand();
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Backfilled {ActivityCount} hackathon activities.", activities.Count);
    }

    private static void BackfillWorkshopActivities(
        ISqlSugarClient sql,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!sql.DbMaintenance.IsAnyTable(nameof(Workshop), false))
        {
            logger.LogInformation("Skipping workshop activity backfill because the Workshop table does not exist.");
            return;
        }

        var activities = sql.Queryable<Workshop>()
            .Where(workshop =>
                !SqlFunc.Subqueryable<Activity>().Where(activity => activity.Id == workshop.Id).Any()
            )
            .Select(workshop => new Activity
            {
                Id = workshop.Id,
                Kind = ActivityKind.HackathonWorkshop,
                Title = workshop.LegacyTitle ?? string.Empty,
                Description = workshop.LegacyDescription ?? string.Empty,
                Location = workshop.LegacyLocation ?? string.Empty,
                StartTime = workshop.LegacyStartTime,
                EndTime = workshop.LegacyEndTime,
                IsPublished = workshop.LegacyIsPublished,
                CreatedAt = workshop.LegacyCreatedAt,
                UpdatedAt = workshop.LegacyUpdatedAt,
            })
            .ToList();

        cancellationToken.ThrowIfCancellationRequested();

        if (activities.Count == 0)
        {
            logger.LogInformation("No workshop activities needed backfilling.");
            return;
        }

        sql.Insertable(activities).ExecuteCommand();
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Backfilled {ActivityCount} workshop activities.", activities.Count);
    }

    private static void BackfillActivityRegistrations(
        ISqlSugarClient sql,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (
            !sql.DbMaintenance.IsAnyTable(nameof(ActivityRegistration), false)
            || !sql.DbMaintenance.IsAnyTable(nameof(Participant), false)
        )
        {
            logger.LogInformation(
                "Skipping activity registration backfill because the required tables do not exist."
            );
            return;
        }

        var registrations = sql.Queryable<Participant>()
            .Where(participant =>
                !SqlFunc.Subqueryable<ActivityRegistration>()
                    .Where(registration => registration.Id == participant.Id)
                    .Any()
            )
            .Select(participant => new ActivityRegistration
            {
                Id = participant.Id,
                ActivityId = participant.HackathonId,
                UserId = participant.UserId,
                Status = participant.WithdrawnAt.HasValue
                    ? ActivityRegistrationStatus.Withdrawn
                    : ActivityRegistrationStatus.Registered,
                RegisteredAt = participant.JoinedAt,
                WithdrawnAt = participant.WithdrawnAt,
            })
            .ToList();

        cancellationToken.ThrowIfCancellationRequested();

        if (registrations.Count == 0)
        {
            logger.LogInformation("No activity registrations needed backfilling.");
            return;
        }

        sql.Insertable(registrations).ExecuteCommand();
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Backfilled {RegistrationCount} activity registrations.", registrations.Count);
    }

    private static void BackfillActivityOrganizers(
        ISqlSugarClient sql,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (
            !sql.DbMaintenance.IsAnyTable(nameof(ActivityOrganizer), false)
            || !sql.DbMaintenance.IsAnyTable(nameof(Organizer), false)
        )
        {
            logger.LogInformation(
                "Skipping activity organizer backfill because the required tables do not exist."
            );
            return;
        }

        var organizers = sql.Queryable<Organizer>()
            .Where(organizer =>
                !SqlFunc.Subqueryable<ActivityOrganizer>()
                    .Where(activityOrganizer => activityOrganizer.Id == organizer.Id)
                    .Any()
            )
            .Select(organizer => new ActivityOrganizer
            {
                Id = organizer.Id,
                ActivityId = organizer.HackathonId,
                UserId = organizer.UserId,
                Type = organizer.Type,
            })
            .ToList();

        cancellationToken.ThrowIfCancellationRequested();

        if (organizers.Count == 0)
        {
            logger.LogInformation("No activity organizers needed backfilling.");
            return;
        }

        sql.Insertable(organizers).ExecuteCommand();
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Backfilled {OrganizerCount} activity organizers.", organizers.Count);
    }

    private static void SeedDevelopmentTemplate(ISqlSugarClient sql, ILogger logger)
    {
        if (!sql.DbMaintenance.IsAnyTable(nameof(Hackathon), false))
        {
            logger.LogInformation(
                "Skipping development seed because the database schema has not been migrated yet."
            );
            return;
        }

        if (sql.Queryable<Hackathon>().Any())
        {
            logger.LogInformation("Skipping development seed because hackathon data already exists.");
            return;
        }

        logger.LogInformation("Seeding development template data.");

        var hackathonId = new Guid("1e2beba8-0dd2-484f-b5b2-4b1b71a084e4");
        // Schedule times are expressed in Singapore time; they are stored as UTC.
        var singaporeOffset = TimeSpan.FromHours(8);
        var eventStart = new DateTimeOffset(2026, 3, 13, 9, 0, 0, singaporeOffset);
        var eventEnd = new DateTimeOffset(2026, 3, 15, 18, 0, 0, singaporeOffset);

        var activity = new Activity
        {
            Id = hackathonId,
            Kind = ActivityKind.Hackathon,
            Title = "HackOMania 2026",
            Description =
                "HackOMania 2026 brings builders together for a weekend of rapid prototyping, learning, and community.",
            Location = "GeeksHacking Innovation Hub",
            StartTime = eventStart,
            EndTime = eventEnd,
            IsPublished = true,
        };
        sql.Insertable(activity).ExecuteCommand();

        var hackathon = new Hackathon
        {
            Id = hackathonId,
            Activity = activity,
            LegacyName = activity.Title,
            LegacyDescription = activity.Description,
            LegacyVenue = activity.Location,
            LegacyIsPublished = activity.IsPublished,
            LegacyEventStartDate = activity.StartTime,
            LegacyEventEndDate = activity.EndTime,
            HomepageUri = new Uri("https://hackomania.geekshacking.com/2026"),
            ShortCode = "HACKO26",
            SubmissionsStartDate = new DateTimeOffset(2026, 3, 13, 10, 0, 0, singaporeOffset),
            ChallengeSelectionEndDate = new DateTimeOffset(2026, 3, 14, 12, 0, 0, singaporeOffset),
            SubmissionsEndDate = new DateTimeOffset(2026, 3, 15, 12, 0, 0, singaporeOffset),
            JudgingStartDate = new DateTimeOffset(2026, 3, 15, 13, 0, 0, singaporeOffset),
            JudgingEndDate = new DateTimeOffset(2026, 3, 15, 18, 0, 0, singaporeOffset),
        };
        sql.Insertable(hackathon).ExecuteCommand();

        var standardQuestions = RegistrationQuestionTemplateService.CreateStandardQuestions(hackathonId);
        var questions = standardQuestions.Select(item => item.Question).ToList();
        var options = standardQuestions.SelectMany(item => item.Options).ToList();

        if (questions.Count > 0)
        {
            sql.Insertable(questions).ExecuteCommand();
        }

        if (options.Count > 0)
        {
            sql.Insertable(options).ExecuteCommand();
        }

        var resources = new List<Resource>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ActivityId = activity.Id,
                Name = "Mentor Office Hours",
                Description = "Redeem a 30-minute session with a domain mentor.",
                RedemptionStmt = "true",
                IsPublished = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                ActivityId = activity.Id,
                Name = "Cloud Credits Pack",
                Description = "Get starter credits for deployment and testing.",
                RedemptionStmt = "true",
                IsPublished = true,
            },
            new()
            {
                Id = Guid.NewGuid(),
                ActivityId = activity.Id,
                Name = "Prototype Kit",
                Description = "Pick up a hardware kit for rapid prototyping.",
                RedemptionStmt = "true",
                IsPublished = true,
            },
        };
        sql.Insertable(resources).ExecuteCommand();

        var testUserId = Guid.NewGuid();
        var testUser = new User
        {
            Id = testUserId,
            FirstName = "gunnicorn",
            LastName = "",
            Email = "anggunq@hotmail.com",
        };
        sql.Insertable(testUser).ExecuteCommand();

        var testGitHub = new GitHubOnlineAccount
        {
            Id = Guid.NewGuid(),
            UserId = testUserId,
            GitHubId = 47025159,
            GitHubLogin = "gunnicorn",
        };
        sql.Insertable(testGitHub).ExecuteCommand();

        var testOrganizer = new Organizer
        {
            Id = Guid.NewGuid(),
            HackathonId = hackathonId,
            UserId = testUserId,
            Type = OrganizerType.Admin,
        };
        sql.Insertable(testOrganizer).ExecuteCommand();

        sql.Insertable(
                new ActivityOrganizer
                {
                    Id = testOrganizer.Id,
                    ActivityId = activity.Id,
                    UserId = testUserId,
                    Type = testOrganizer.Type,
                }
            )
            .ExecuteCommand();

        logger.LogInformation("Development template data was seeded.");
    }
}
