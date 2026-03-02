using NCrontab;

namespace AIECMSApi.Services
{
    public abstract class CronJobService : IHostedService, IDisposable
    {
        private System.Timers.Timer _timer;
        private readonly CrontabSchedule _schedule;
        private DateTime _nextRun;

        protected CronJobService(string cronExpression)
        {
            _schedule = CrontabSchedule.Parse(cronExpression);
            _nextRun = _schedule.GetNextOccurrence(DateTime.UtcNow);
        }

        public virtual async Task StartAsync(CancellationToken cancellationToken)
        {
            await ScheduleJob(cancellationToken);
        }

        protected virtual async Task ScheduleJob(CancellationToken cancellationToken)
        {
            var delay = _nextRun - DateTime.UtcNow;
            if (delay <= TimeSpan.Zero)
            {
                _nextRun = _schedule.GetNextOccurrence(DateTime.UtcNow);
                delay = _nextRun - DateTime.UtcNow;
            }

            _timer = new System.Timers.Timer(delay.TotalMilliseconds);
            _timer.Elapsed += async (sender, args) =>
            {
                _timer.Dispose(); // Reset and dispose timer
                _timer = null;

                if (!cancellationToken.IsCancellationRequested)
                {
                    await DoWork(cancellationToken);
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    await ScheduleJob(cancellationToken); // Reschedule next
                }
            };
            _timer.Start();
            await Task.CompletedTask;
        }

        public virtual async Task DoWork(CancellationToken cancellationToken)
        {
            await Task.Delay(5000, cancellationToken); // Override this method
        }

        public virtual async Task StopAsync(CancellationToken cancellationToken)
        {
            _timer?.Stop();
            await Task.CompletedTask;
        }

        public virtual void Dispose()
        {
            _timer?.Dispose();
        }
    }
}
