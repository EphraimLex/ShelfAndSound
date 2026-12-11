namespace ShelfAndSound.IntegrationTests;

// Controls the current time during loan expiry tests.
internal sealed class TestClock : TimeProvider
{
   private DateTimeOffset utcNow;

   public TestClock(DateTimeOffset initialTime)
   {
      SetUtcNow(initialTime);
   }

   public override DateTimeOffset GetUtcNow() => utcNow;

   public void SetUtcNow(DateTimeOffset value)
   {
      utcNow = value.ToUniversalTime();
   }
}