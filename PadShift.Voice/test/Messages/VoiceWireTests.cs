using System.Text;
using PadShift.Voice.Messages;

namespace PadShift.Voice.Tests.Messages;

public class VoiceWireTests {
    [Fact]
    public void MessagesArriveInOrderAsTheyWereSent() {
        var stream = new MemoryStream();
        VoiceRequest[] sent = [new(1, VoiceRequestKind.Listen), new(1, VoiceRequestKind.Finish)];
        foreach (var request in sent) VoiceWire.Write(stream, request);
        stream.Position = 0;
        Assert.Equal(sent[0], VoiceWire.Read<VoiceRequest>(stream));
        Assert.Equal(sent[1], VoiceWire.Read<VoiceRequest>(stream));
        Assert.Null(VoiceWire.Read<VoiceRequest>(stream));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"Id":1,"Kind":"Format"}""")]
    [InlineData("""{"Id":1,"Kind":0}""")]
    [InlineData("""{"Id":1,"Kind":"Listen","Run":"calc"}""")]
    public void AnythingElseIsRefused(string body) {
        Assert.Throws<InvalidDataException>(() =>
            VoiceWire.Read<VoiceRequest>(Frame(Encoding.UTF8.GetByteCount(body), body))
        );
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(VoiceWire.LongestMessage + 1)]
    public void AWrongLengthIsRefusedBeforeAnythingIsReserved(int length) {
        Assert.Throws<InvalidDataException>(() => VoiceWire.Read<VoiceRequest>(Frame(length, "")));
    }

    [Fact]
    public void AMessageThatStopsHalfwayMeansTheOtherSideIsGone() {
        Assert.Null(VoiceWire.Read<VoiceRequest>(Frame(50, "{")));
    }

    private static MemoryStream Frame(int length, string body) {
        return new MemoryStream([.. BitConverter.GetBytes(length), .. Encoding.UTF8.GetBytes(body)]);
    }
}
