using Module.Business.Business;
using Module.Business.Services.BusinessOperations;
using Shared.Abstractions.Enum;
using Shared.Abstractions.ICommunication;
using System.Threading;
using System.Threading.Tasks;

namespace TestProject;

[TestFixture]
public sealed class S7BusinessTests
{
    [Test]
    public void WaitAddressUntil_WhenReadValueMatches_ReturnsTrue()
    {
        FakePlcCommunication plcCommunication = new("5");
        BusinessExecutionContext context = new();
        S7Business business = new();
        business.AttachContext(context);

        bool result = business.WaitAddressUntil(
            plcCommunication,
            "D100",
            "Decimal",
            ">=",
            "5",
            100,
            1,
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.True);
            Assert.That(context.Datas["matched"], Is.EqualTo("True"));
        });
    }

    [Test]
    public void WaitAddressUntil_WhenReadValueDoesNotMatch_ReturnsFalseAfterTimeout()
    {
        FakePlcCommunication plcCommunication = new("1");
        BusinessExecutionContext context = new();
        S7Business business = new();
        business.AttachContext(context);

        bool result = business.WaitAddressUntil(
            plcCommunication,
            "D100",
            "Decimal",
            ">",
            "5",
            20,
            1,
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.False);
            Assert.That(business.ErrorMessage, Does.Contain("超时"));
            Assert.That(context.Datas["matched"], Is.EqualTo("False"));
        });
    }

    private sealed class FakePlcCommunication : IPlcCommunication
    {
        private readonly string _value;

        public FakePlcCommunication(string value)
        {
            _value = value;
        }

        public PlcReadResult Read(string address, int length, DataType dataType = DataType.Decimal)
        {
            return PlcReadResult.Create(true, address, length, dataType, _value);
        }

        public Task<PlcReadResult> ReadAsync(
            string address,
            int length,
            DataType dataType = DataType.Decimal,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Read(address, length, dataType));
        }

        public PlcWriteResult Write(string address, string value, DataType dataType = DataType.Decimal)
        {
            return PlcWriteResult.Create(true, address, value, dataType, "OK");
        }

        public Task<PlcWriteResult> WriteAsync(
            string address,
            string value,
            DataType dataType = DataType.Decimal,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Write(address, value, dataType));
        }
    }
}
