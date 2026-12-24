using System.Text;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Infrastructure.Ollama;

namespace DutchGovRag.UnitTests.Mail;

public class MailPromptTests
{
    /// <summary>
    /// Ollama drops the start of a prompt that is too long, which is where the instructions are. A token is at least one
    /// byte, so a prompt with fewer bytes than the model can handle in tokens always fits.
    /// </summary>
    [Test]
    public void Create_GivenLongestMail_ShouldAlwaysFitInTheModel()
    {
        var mail = new IncomingMail(
            new string('a', IncomingMail.MaxSenderBytes), new string('b', IncomingMail.MaxSubjectBytes), new string('c', IncomingMail.MaxBodyBytes));

        // The model adds a few tokens around every message.
        const int Overhead = 100;
        MailPrompt.Create(mail).Sum(message => Encoding.UTF8.GetByteCount(message.Text)).Should().BeLessThan(OllamaModels.ContextLength - Overhead);
    }
}
