using AwesomeAssertions;
using DutchGovRag.Domain.Documents;

namespace DutchGovRag.UnitTests.Import;

public class InternalDocumentTests
{
    private static readonly DocumentName Name = new("Handleiding");
    private static readonly DocumentSection Section = new(Name, "Tekst.");

    [Test]
    public void Create_GivenListThatChangesLater_ShouldKeepItsReaders()
    {
        List<string> readers = ["/legal"];
        var document = Create("https://intranet.example", readers, [Section]);

        readers.Clear();

        document.ReaderGroups.Should().Equal("/legal");
    }

    [Test]
    public void Create_GivenNoReaders_ShouldThrow()
    {
        FluentActions.Invoking(() => Create("https://intranet.example", [], [Section])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Create("https://intranet.example", ["/legal", " "], [Section])).Should().Throw<ArgumentException>();
    }

    [Test]
    [Arguments("http://intranet.example")]
    [Arguments("javascript:alert(1)")]
    [Arguments("/handleiding")]
    public void Create_GivenLinkWithoutHttps_ShouldThrow(string source) =>
        FluentActions.Invoking(() => Create(source, ["/legal"], [Section])).Should().Throw<ArgumentException>();

    [Test]
    public void Create_GivenNoSections_ShouldThrow() =>
        FluentActions.Invoking(() => Create("https://intranet.example", ["/legal"], [])).Should().Throw<ArgumentException>();

    [Test]
    public void CreateSection_GivenLines_ShouldMakeAParagraphOfEach() =>
        new DocumentSection(Name, "Eerste.\r\n\n  Tweede. \n").Paragraphs.Should().Equal("Eerste.", "Tweede.");

    [Test]
    public void CreateSection_GivenNoText_ShouldThrow() =>
        FluentActions.Invoking(() => new DocumentSection(Name, " \n")).Should().Throw<ArgumentException>();

    [Test]
    [Arguments("", false)]
    [Arguments(" ", false)]
    [Arguments(null, false)]
    [Arguments("2. Termijnen", true)]
    public void IsValidName_GivenValue_ShouldNeedText(string? value, bool expected) =>
        DocumentName.IsValid(value).Should().Be(expected);

    [Test]
    public void CreateName_GivenLength_ShouldHaveMaximum()
    {
        new DocumentName(new string('a', DocumentName.MaxLength)).Value.Should().HaveLength(DocumentName.MaxLength);
        FluentActions.Invoking(() => new DocumentName(new string('a', DocumentName.MaxLength + 1))).Should().Throw<ArgumentException>();
    }

    private static InternalDocument Create(string source, IReadOnlyList<string> readers, IReadOnlyList<DocumentSection> sections) =>
        new(new DocumentId("handleiding"), Name, new Uri(source, UriKind.RelativeOrAbsolute), readers, sections);
}
