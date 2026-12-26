using System.Text;
using DutchGovRag.Domain.WooRequests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Maps the domain model itself, without a second set of classes: every rule about a request is in there (ADR 17).</summary>
internal sealed class WooRequestConfiguration : IEntityTypeConfiguration<WooRequest>, IEntityTypeConfiguration<WooRequestLogEntry>
{
    public void Configure(EntityTypeBuilder<WooRequest> request)
    {
        request.ToTable("woo_requests");
        request.HasKey(entity => entity.Id).HasName("woo_requests_pkey");
        request.Property(entity => entity.Id).HasColumnName("id").ValueGeneratedNever();
        request.Property(entity => entity.ReceivedOn).HasColumnName("received_on");
        request.Property(entity => entity.Status).HasColumnName("status").HasConversion<string>();
        request.Property(entity => entity.Applicant).HasColumnName("applicant").HasConversion<StorableText>();
        request.PrimitiveCollection(entity => entity.RequestedInformation).HasColumnName("requested_information")
            .ElementType().HasConversion<StorableText>();
        request.Property(entity => entity.Period).HasColumnName("period").HasConversion<StorableText>();
        request.Property(entity => entity.Model).HasColumnName("model");
        request.Ignore(entity => entity.Deadline);

        // PostgreSQL changes this system column with every update of the row. When it differs, someone else was earlier.
        request.Property<uint>("Version").IsRowVersion();

        request.ComplexProperty(entity => entity.Mail, mail =>
        {
            mail.Property(entity => entity.Sender).HasColumnName("mail_sender").HasConversion<StorableText>();
            mail.Property(entity => entity.Subject).HasColumnName("mail_subject").HasConversion<StorableText>();
            mail.Property(entity => entity.Body).HasColumnName("mail_body").HasConversion<StorableText>();
        });

        request.OwnsMany(entity => entity.Problems, problem =>
        {
            problem.ToTable("woo_request_problems");
            problem.WithOwner().HasForeignKey("RequestId").HasConstraintName("woo_request_problems_request_id_fkey");
            problem.Property<Guid>("RequestId").HasColumnName("request_id");
            problem.Property(entity => entity.Field).HasColumnName("field").HasConversion<string>();
            problem.Property(entity => entity.Reason).HasColumnName("reason").HasConversion<string>();
            problem.HasKey("RequestId", nameof(ProposalProblem.Field), nameof(ProposalProblem.Reason)).HasName("woo_request_problems_pkey");
        });

        request.HasMany(entity => entity.Log).WithOne().HasForeignKey("RequestId").HasConstraintName("woo_request_log_request_id_fkey");
        request.Navigation(entity => entity.Log).AutoInclude();
    }

    public void Configure(EntityTypeBuilder<WooRequestLogEntry> entry)
    {
        entry.ToTable("woo_request_log");
        entry.Property<Guid>("RequestId").HasColumnName("request_id");
        entry.Property(entity => entity.Number).HasColumnName("number").ValueGeneratedNever();
        entry.HasKey("RequestId", nameof(WooRequestLogEntry.Number)).HasName("woo_request_log_pkey");
        entry.Property(entity => entity.At).HasColumnName("at");
        entry.Property(entity => entity.Action).HasColumnName("action").HasConversion<string>();
        entry.Property(entity => entity.Field).HasColumnName("field").HasConversion<string>();
        entry.Property(entity => entity.OldValue).HasColumnName("old_value").HasConversion<StorableText>();
        entry.Property(entity => entity.NewValue).HasColumnName("new_value").HasConversion<StorableText>();
        entry.Property(entity => entity.Reason).HasColumnName("reason").HasConversion<StorableText>();
        entry.ComplexProperty(entity => entity.By, by =>
        {
            by.Property(entity => entity.Id).HasColumnName("employee_id");
            by.Property(entity => entity.Name).HasColumnName("employee_name");
        });
    }

    /// <summary>
    /// PostgreSQL refuses the character U+0000 and half of a pair in a text, and an outsider can put them in a mail. They
    /// become the sign for an unreadable character. Leaving them out could make a required text empty, and then the
    /// request can never be read again.
    /// </summary>
    private sealed class StorableText() : ValueConverter<string, string>(text => MakeStorable(text), text => text)
    {
        // Encoding to UTF-8 replaces half of a pair by itself.
        private static string MakeStorable(string text) =>
            Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)).Replace('\0', '\uFFFD');
    }
}
