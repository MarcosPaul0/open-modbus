using OpenModbus.Domain.Variables;

namespace OpenModbus.Application.Reading;

/// <summary>What was due at one moment. It is read completely before anything is read again.</summary>
internal sealed record Batch(Opening Opening, IReadOnlyDictionary<VariableId, Question> Asked);
