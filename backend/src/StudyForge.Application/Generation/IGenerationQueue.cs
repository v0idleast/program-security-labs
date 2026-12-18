namespace StudyForge.Application.Generation;

/// <summary>Hands jobs to the background worker. In memory; unfinished jobs are found again in the database after a restart.</summary>
public interface IGenerationQueue
{
    /// <summary>Adds a job. Adding one twice is harmless.</summary>
    void Enqueue(Guid jobId);

    /// <summary>Interrupts the job if the worker is busy with it right now.</summary>
    void Interrupt(Guid jobId);
}
