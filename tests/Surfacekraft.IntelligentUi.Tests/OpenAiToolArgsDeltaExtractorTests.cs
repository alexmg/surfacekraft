using System.ClientModel.Primitives;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using OpenAI.Chat;
using OpenAI.Responses;

namespace Surfacekraft.IntelligentUi.Tests;

public sealed class OpenAiToolArgsDeltaExtractorTests
{
    [Fact]
    public void Extract_ChatCompletionsStreamingChunks_TracksIndexAndEmitsIncrementalDeltas()
    {
        var extractor = new OpenAiToolArgsDeltaExtractor();

        var chunk1 = ModelReaderWriter.Read<StreamingChatCompletionUpdate>(BinaryData.FromString("""
            {
              "id": "chatcmpl-1",
              "object": "chat.completion.chunk",
              "created": 1700000000,
              "model": "gpt-4o",
              "choices": [
                {
                  "index": 0,
                  "delta": {
                    "role": "assistant",
                    "tool_calls": [
                      {
                        "index": 0,
                        "id": "call_abc",
                        "type": "function",
                        "function": {
                          "name": "generateSandboxedUi",
                          "arguments": "{\"initialHeight\":360,\"html\":\"<div"
                        }
                      }
                    ]
                  }
                }
              ]
            }
            """))!;

        var chunk2 = ModelReaderWriter.Read<StreamingChatCompletionUpdate>(BinaryData.FromString("""
            {
              "id": "chatcmpl-1",
              "object": "chat.completion.chunk",
              "created": 1700000000,
              "model": "gpt-4o",
              "choices": [
                {
                  "index": 0,
                  "delta": {
                    "tool_calls": [
                      {
                        "index": 0,
                        "function": {
                          "arguments": ">Live!</div>\"}"
                        }
                      }
                    ]
                  }
                }
              ]
            }
            """))!;

        var d1 = extractor.Extract(new ChatResponseUpdate { RawRepresentation = chunk1 }).ToList();
        var d2 = extractor.Extract(new ChatResponseUpdate { RawRepresentation = chunk2 }).ToList();

        d1.Should().ContainSingle();
        d1[0].CallId.Should().Be("call_abc");
        d1[0].ToolName.Should().Be("generateSandboxedUi");
        d1[0].ArgumentsDelta.Should().Be("{\"initialHeight\":360,\"html\":\"<div");

        d2.Should().ContainSingle();
        d2[0].CallId.Should().Be("call_abc");
        d2[0].ToolName.Should().Be("generateSandboxedUi");
        d2[0].ArgumentsDelta.Should().Be(">Live!</div>\"}");
    }

    [Fact]
    public void Extract_ResponsesApiStreamingUpdates_TracksItemIdAndEmitsStartDeltaDone()
    {
#pragma warning disable OPENAI001
        var extractor = new OpenAiToolArgsDeltaExtractor();

        var added = ModelReaderWriter.Read<StreamingResponseUpdate>(BinaryData.FromString("""
            {
              "type": "response.output_item.added",
              "output_index": 0,
              "sequence_number": 1,
              "item": {
                "type": "function_call",
                "id": "fc_item_1",
                "call_id": "call_resp_1",
                "name": "generateSandboxedUi",
                "arguments": "",
                "status": "in_progress"
              }
            }
            """))!;

        var delta = ModelReaderWriter.Read<StreamingResponseUpdate>(BinaryData.FromString("""
            {
              "type": "response.function_call_arguments.delta",
              "item_id": "fc_item_1",
              "output_index": 0,
              "sequence_number": 2,
              "delta": "{\"initialHeight\":400,\"html\":\"<p>Hi</p>\"}"
            }
            """))!;

        var done = ModelReaderWriter.Read<StreamingResponseUpdate>(BinaryData.FromString("""
            {
              "type": "response.function_call_arguments.done",
              "item_id": "fc_item_1",
              "output_index": 0,
              "sequence_number": 3,
              "arguments": "{\"initialHeight\":400,\"html\":\"<p>Hi</p>\"}"
            }
            """))!;

        var e1 = extractor.Extract(new ChatResponseUpdate { RawRepresentation = added }).ToList();
        var e2 = extractor.Extract(new ChatResponseUpdate { RawRepresentation = delta }).ToList();
        var e3 = extractor.Extract(new ChatResponseUpdate { RawRepresentation = done }).ToList();

        e1.Should().ContainSingle();
        e1[0].CallId.Should().Be("call_resp_1");
        e1[0].ToolName.Should().Be("generateSandboxedUi");
        e1[0].IsCompleted.Should().BeFalse();

        e2.Should().ContainSingle();
        e2[0].CallId.Should().Be("call_resp_1");
        e2[0].ArgumentsDelta.Should().Be("{\"initialHeight\":400,\"html\":\"<p>Hi</p>\"}");

        e3.Should().ContainSingle();
        e3[0].CallId.Should().Be("call_resp_1");
        e3[0].IsCompleted.Should().BeTrue();
#pragma warning restore OPENAI001
    }
}
