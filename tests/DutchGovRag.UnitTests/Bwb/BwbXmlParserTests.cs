using System.Xml.Linq;
using AwesomeAssertions;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure.Bwb;

namespace DutchGovRag.UnitTests.Bwb;

public class BwbXmlParserTests
{
    [Test]
    public void Parse_ShouldReadLawAndArticleWithItsContext()
    {
        var law = Parse("""
            <hoofdstuk status="goed">
              <kop><label>Hoofdstuk</label><nr>1</nr><titel>Inleidende bepalingen </titel></kop>
              <artikel status="goed">
                <kop><label>Artikel</label><nr>1:1</nr><titel>Definities</titel></kop>
                <al>Een <intref>besluit</intref> is
                    schriftelijk. </al>
                <meta-data><jcis>
                  <jci verwijzing="1.0:c:BWBR0005537&amp;artikel=1%3A1" />
                  <jci verwijzing="jci1.3:c:BWBR0005537&amp;hoofdstuk=1&amp;artikel=1:1" />
                </jcis></meta-data>
              </artikel>
            </hoofdstuk>
            """);

        law.Title.Should().Be("Testwet");
        law.ValidFrom.Should().Be(new DateOnly(2026, 12, 11));
        law.Articles.Should().ContainSingle().Which.Should().BeEquivalentTo(new Article(
            "Artikel 1:1",
            "Definities",
            ["Hoofdstuk 1 Inleidende bepalingen"],
            ["Een besluit is schriftelijk."],
            new Uri("https://wetten.overheid.nl/jci1.3:c:BWBR0005537&hoofdstuk=1&artikel=1:1")));
    }

    [Test]
    public void Parse_GivenParagraphsAndNestedLists_ShouldGiveNumberedBlocksInOrder()
    {
        var law = Parse("""
            <artikel>
              <kop><label>Artikel</label><nr>1</nr></kop>
              <lid><lidnr>1</lidnr><al>Verstaan wordt onder:</al>
                <lijst>
                  <li><li.nr>a.</li.nr><al>orgaan:</al>
                    <lijst><li><li.nr>1°.</li.nr><al>een college;</al></li></lijst>
                  </li>
                  <li><al>zonder nummer.</al></li>
                </lijst>
                <al>Slotzin.</al>
              </lid>
              <lid><lidnr>2</lidnr><al>Tweede lid.</al></lid>
            </artikel>
            """);

        law.Articles.Single().Blocks.Should().Equal(
            "1 Verstaan wordt onder:", "a. orgaan:", "1°. een college;", "zonder nummer.", "Slotzin.", "2 Tweede lid.");
    }

    [Test]
    [Arguments("""<artikel status="vervallen"><al>Oud.</al></artikel>""")]
    [Arguments("""<artikel status="nogniet"><al>Toekomst.</al></artikel>""")]
    [Arguments("""<hoofdstuk status="nogniet"><artikel status="goed"><al>Toekomst.</al></artikel></hoofdstuk>""")]
    [Arguments("""<artikel><al><redactie type="vervanging">Wijzigt een andere wet.</redactie></al></artikel>""")]
    public void Parse_GivenArticleWithoutTextInForce_ShouldLeaveItOut(string article) =>
        Parse(article).Articles.Should().BeEmpty();

    [Test]
    public void Parse_GivenEditorialNotes_ShouldOnlyDropNotesThatReplaceText()
    {
        var law = Parse("""
            <artikel>
              <al><redactie type="extra">Voor overige gevallen geldt:</redactie></al>
              <lid><lidnr>1</lidnr><al><redactie type="vervanging">Dit lid is nog niet in werking getreden.</redactie></al></lid>
              <lid><lidnr>2</lidnr><al>Geldende tekst.</al></lid>
            </artikel>
            """);

        law.Articles.Single().Blocks.Should().Equal("Voor overige gevallen geldt:", "2 Geldende tekst.");
    }

    [Test]
    public void Parse_GivenArticleWithoutNumberOrReference_ShouldUseTitleAndLinkToLaw()
    {
        var article = Parse("<artikel><kop><titel>Algemene bepaling</titel></kop><al>Tekst.</al></artikel>").Articles.Single();

        article.Label.Should().Be("Algemene bepaling");
        article.Title.Should().BeNull();
        article.Source.Should().Be(new Uri("https://wetten.overheid.nl/BWBR0005537/2026-12-11"));
    }

    private static Law Parse(string lawText) =>
        BwbXmlParser.Parse(new BwbId("BWBR0005537"), XDocument.Parse($"""
            <toestand inwerkingtreding="2026-12-11">
              <wetgeving>
                <citeertitel>Testwet<meta-data>Stb. 1992</meta-data></citeertitel>
                <wet-besluit>
                  <wettekst>{lawText}</wettekst>
                  <bijlage><artikel><al>Bijlage.</al></artikel></bijlage>
                </wet-besluit>
              </wetgeving>
            </toestand>
            """, LoadOptions.PreserveWhitespace));
}
