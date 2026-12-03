using AiBA.Contracts;

namespace AiBA.Bootstrap
{
    // A cursor covers one input stream and one event stream for a single match instance.
    public sealed class RackRushMessageCursor
    {
        private long runId;
        private long lastCommand;
        private long lastNotice;

        public bool BeginRun(long nextRunId)
        {
            if (nextRunId <= runId)
                return false;

            runId = nextRunId;
            lastCommand = 0;
            lastNotice = 0;
            return true;
        }

        public bool TryAcceptCommand(RackRushCommand command)
        {
            if (runId == 0 || command.runId != runId || command.sequence <= lastCommand ||
                command.tick < 0 || command.kind == RackRushInput.Unspecified)
                return false;

            lastCommand = command.sequence;
            return true;
        }

        public bool TryAcceptNotice(RackRushNotice notice)
        {
            if (runId == 0 || notice.runId != runId || notice.sequence <= lastNotice ||
                notice.tick < 0 || notice.kind == RackRushEvent.Unspecified)
                return false;

            lastNotice = notice.sequence;
            return true;
        }
    }
}
