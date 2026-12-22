namespace MemeUp.AI;

/// <summary>
/// Every place the product calls a model. Each feature is routed to its own provider and model
/// (ADR-0005), so a cheap model can do bulk work while a stronger or vision-capable one does the rest.
/// </summary>
public enum AiFeature
{
    /// <summary>Vision + OCR: transcript and scene description of a Meme.</summary>
    MemeAnalysis,

    /// <summary>Meme Card: translation, humour explanation, Kulturnotiz, vocabulary, CEFR Level.</summary>
    CardGeneration,

    /// <summary>Choice Tasks generated from a Meme Card.</summary>
    TaskGeneration,

    /// <summary>Second opinion on generated content before it reaches the Review Queue.</summary>
    Critic,

    /// <summary>"Warum ist das lustig?" chat about one Meme.</summary>
    Tutor,

    /// <summary>Grading of Free-Answer Tasks.</summary>
    AnswerGrading,

    /// <summary>Image generation: the neutral scene of a Fallback Illustration (an image model, not a chat model).</summary>
    Illustration,
}
