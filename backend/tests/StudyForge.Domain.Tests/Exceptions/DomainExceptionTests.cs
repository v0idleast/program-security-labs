using StudyForge.Domain.Exceptions;

namespace StudyForge.Domain.Tests.Exceptions;

public sealed class DomainExceptionTests
{
    [Fact]
    public void InvalidStateTransition_DescribesEntityStateAndAction()
    {
        var exception = new InvalidStateTransitionException("Card", "Rejected", "Accept");

        exception.Should().BeAssignableTo<DomainException>();
        exception.Message.Should().Be("Card in state 'Rejected' cannot perform 'Accept'.");
        exception.EntityName.Should().Be("Card");
        exception.FromState.Should().Be("Rejected");
        exception.Action.Should().Be("Accept");
    }

    [Fact]
    public void EntityNotFound_DescribesEntityAndId()
    {
        var id = Guid.Parse("8b0f6c3e-2f4a-4c55-9a51-2d0d5a7f1e11");

        var exception = new EntityNotFoundException("Deck", id);

        exception.Should().BeAssignableTo<DomainException>();
        exception.Message.Should().Be($"Deck '{id}' was not found.");
        exception.Id.Should().Be(id);
    }
}
