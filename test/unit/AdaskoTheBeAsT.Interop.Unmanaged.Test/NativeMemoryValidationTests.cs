using System;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.Interop.Unmanaged.Test;

#pragma warning disable SA1121

public class NativeMemoryValidationTests
{
    private static readonly nuint _maxNuint = IntPtr.Size == 8
        ? unchecked((nuint)ulong.MaxValue)
        : unchecked((nuint)uint.MaxValue);

    [Fact]
    public void CheckedToInt32_ValidatesRangeAndDetectsOverflow()
    {
        NativeMemoryValidation.CheckedToInt32(0).Should().Be(0);
        NativeMemoryValidation.CheckedToInt32((nuint)int.MaxValue).Should().Be(int.MaxValue);

        Action overflowMax = () => _ = NativeMemoryValidation.CheckedToInt32(_maxNuint);
        overflowMax.Should().Throw<OverflowException>();

        if (IntPtr.Size == 8)
        {
            Action overflowJustOver = () => _ = NativeMemoryValidation.CheckedToInt32((nuint)int.MaxValue + 1);
            overflowJustOver.Should().Throw<OverflowException>();
        }
    }

    [Fact]
    public void CheckedMultiply_DetectsNativeUnsignedOverflow()
    {
        NativeMemoryValidation.CheckedMultiply(0, _maxNuint).Should().Be((nuint)0);
        NativeMemoryValidation.CheckedMultiply(16, 32).Should().Be((nuint)512);

        Action overflow = () => _ = NativeMemoryValidation.CheckedMultiply(_maxNuint, 2);
        overflow.Should().Throw<OverflowException>();
    }

    [Fact]
    public void CheckedAllocationByteCount_RejectsNegativesAndOverflow()
    {
        NativeMemoryValidation.CheckedAllocationByteCount(0, 16).Should().Be(0);
        NativeMemoryValidation.CheckedAllocationByteCount(10, 0).Should().Be(0);
        NativeMemoryValidation.CheckedAllocationByteCount(12, 8).Should().Be(96);

        Action negativeCount = () => _ = NativeMemoryValidation.CheckedAllocationByteCount(-1, 8);
        Action negativeSize = () => _ = NativeMemoryValidation.CheckedAllocationByteCount(8, -1);
        Action overflow = () => _ = NativeMemoryValidation.CheckedAllocationByteCount(int.MaxValue, 2);

        negativeCount.Should().Throw<ArgumentOutOfRangeException>();
        negativeSize.Should().Throw<ArgumentOutOfRangeException>();
        overflow.Should().Throw<OverflowException>();
    }

    [Fact]
    public void CheckedNullTerminatedByteCount_ReservesTerminatorWithOverflowCheck()
    {
        NativeMemoryValidation.CheckedNullTerminatedByteCount(0).Should().Be(1);
        NativeMemoryValidation.CheckedNullTerminatedByteCount(41).Should().Be(42);

        Action negative = () => _ = NativeMemoryValidation.CheckedNullTerminatedByteCount(-1);
        Action overflow = () => _ = NativeMemoryValidation.CheckedNullTerminatedByteCount(int.MaxValue);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        overflow.Should().Throw<OverflowException>();
    }

    [Fact]
    public void ValidatePointerAndLength_RejectsNullWithPositiveLengthAndNegativeOrExcessiveLengths()
    {
        NativeMemoryValidation.ValidatePointerAndLength(0, (nuint)0).Should().Be(0);
        NativeMemoryValidation.ValidatePointerAndLength(0x1000, (nuint)0).Should().Be(0);
        NativeMemoryValidation.ValidatePointerAndLength(0x1000, (nuint)128).Should().Be(128);

        NativeMemoryValidation.ValidatePointerAndLength(0, 0);
        NativeMemoryValidation.ValidatePointerAndLength(0x1000, 0);
        NativeMemoryValidation.ValidatePointerAndLength(0x1000, 128);

        Action nullWithPositiveUInt = () => _ = NativeMemoryValidation.ValidatePointerAndLength(0, (nuint)1);
        Action nullWithPositiveInt = () => NativeMemoryValidation.ValidatePointerAndLength(0, 1);
        Action negativeInt = () => NativeMemoryValidation.ValidatePointerAndLength(0x1000, -1);
        Action excessiveUInt = () => _ = NativeMemoryValidation.ValidatePointerAndLength(0x1000, _maxNuint);

        nullWithPositiveUInt.Should().Throw<ArgumentException>();
        nullWithPositiveInt.Should().Throw<ArgumentException>();
        negativeInt.Should().Throw<ArgumentOutOfRangeException>();
        excessiveUInt.Should().Throw<OverflowException>();
    }
}
