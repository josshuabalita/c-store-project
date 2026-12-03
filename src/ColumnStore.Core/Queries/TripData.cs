namespace ColumnStore.Core.Queries;

/// <summary>The trip columns every configuration is built from. All arrays have the same length.</summary>
public sealed class TripData
{
    public TripData(
        int[] vendor,
        int[] paymentType,
        int[] passengerCount,
        int[] pickupDay,
        int[] distanceHundredths,
        int[] fareCents,
        int[] tipCents)
    {
        var rows = vendor.Length;
        if (new[] { paymentType, passengerCount, pickupDay, distanceHundredths, fareCents, tipCents }.Any(c => c.Length != rows))
        {
            throw new ArgumentException("All columns must have the same number of rows.");
        }

        Vendor = vendor;
        PaymentType = paymentType;
        PassengerCount = passengerCount;
        PickupDay = pickupDay;
        DistanceHundredths = distanceHundredths;
        FareCents = fareCents;
        TipCents = tipCents;
    }

    public int RowCount => Vendor.Length;

    public int[] Vendor { get; }

    public int[] PaymentType { get; }

    public int[] PassengerCount { get; }

    public int[] PickupDay { get; }

    public int[] DistanceHundredths { get; }

    public int[] FareCents { get; }

    public int[] TipCents { get; }
}
