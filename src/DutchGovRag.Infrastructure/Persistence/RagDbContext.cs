using DutchGovRag.Domain.WooRequests;
using DutchGovRag.Infrastructure.Ollama;
using Microsoft.EntityFrameworkCore;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>The tables of the assistant. After a change here, add a migration; see CLAUDE.md for the command.</summary>
internal sealed class RagDbContext(DbContextOptions<RagDbContext> options) : DbContext(options)
{
    public DbSet<StoredDocument> Documents => Set<StoredDocument>();

    public DbSet<StoredChunk> Chunks => Set<StoredChunk>();

    public DbSet<StoredSearchQuestion> SearchQuestions => Set<StoredSearchQuestion>();

    public DbSet<WooRequest> WooRequests => Set<WooRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.Entity<StoredDocument>(document =>
        {
            document.ToTable("documents");
            document.HasKey(entity => entity.Id).HasName("documents_pkey");
            document.Property(entity => entity.Id).HasColumnName("id");
            document.PrimitiveCollection(entity => entity.ReaderGroups).HasColumnName("reader_groups");
            document.Property(entity => entity.SourceFingerprint).HasColumnName("source_fingerprint");
        });

        modelBuilder.Entity<StoredChunk>(chunk =>
        {
            chunk.ToTable("chunks");
            chunk.HasKey(entity => entity.Id).HasName("chunks_pkey");
            chunk.Property(entity => entity.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            chunk.Property(entity => entity.DocumentId).HasColumnName("document_id");
            chunk.Property(entity => entity.Citation).HasColumnName("citation");
            chunk.Property(entity => entity.Text).HasColumnName("text");
            chunk.Property(entity => entity.ArticleText).HasColumnName("article_text");
            chunk.Property(entity => entity.Source).HasColumnName("source");
            chunk.Property(entity => entity.Embedding).HasColumnName("embedding").HasColumnType($"vector({OllamaModels.EmbeddingDimensions})");
            chunk.HasIndex(entity => entity.DocumentId).HasDatabaseName("ix_chunks_document_id");
            chunk.HasOne(entity => entity.Document).WithMany().HasForeignKey(entity => entity.DocumentId)
                .HasConstraintName("chunks_document_id_fkey").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StoredSearchQuestion>(question =>
        {
            question.ToTable("search_questions");
            question.HasKey(entity => entity.Id).HasName("search_questions_pkey");
            question.Property(entity => entity.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            question.Property(entity => entity.ChunkId).HasColumnName("chunk_id");
            question.Property(entity => entity.Text).HasColumnName("text");
            question.Property(entity => entity.Embedding).HasColumnName("embedding").HasColumnType($"vector({OllamaModels.EmbeddingDimensions})");
            question.HasIndex(entity => entity.ChunkId).HasDatabaseName("ix_search_questions_chunk_id");
            question.HasOne<StoredChunk>().WithMany(chunk => chunk.Questions).HasForeignKey(entity => entity.ChunkId)
                .HasConstraintName("search_questions_chunk_id_fkey").OnDelete(DeleteBehavior.Cascade);
        });

        var wooRequests = new WooRequestConfiguration();
        modelBuilder.ApplyConfiguration<WooRequest>(wooRequests);
        modelBuilder.ApplyConfiguration<WooRequestLogEntry>(wooRequests);
    }
}
