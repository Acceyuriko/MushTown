using MushTown.Exporter;
using MushTown.Shared;

namespace MushTown.Tests;

// Spine 2.1 JSON: additive slots, meshes, linkedmesh resolution, events and
// the shared FFD inheritance. The WZ has no linkedmesh sample, so this
// fixture proves the branch instead of claiming a real rig has one.
[TestClass]
public sealed class BossSpineJsonReaderTests
{
    private const string AtlasText =
        "page.png\nsize: 8,8\nformat: RGBA8888\nfilter: Linear,Linear\nrepeat: none\n" +
        "box\n  rotate: false\n  xy: 0, 0\n  size: 2, 2\n  orig: 2, 2\n  offset: 0, 0\n  index: -1\n" +
        "box2\n  rotate: false\n  xy: 4, 4\n  size: 2, 2\n  orig: 2, 2\n  offset: 0, 0\n  index: -1\n";

    private const string Json = """
    {
      "skeleton": { "spine": "2.1.25", "hash": "h", "width": 10, "height": 20 },
      "bones": [
        { "name": "root" },
        { "name": "body", "parent": "root", "x": 1, "y": 2 }
      ],
      "slots": [
        { "name": "body", "bone": "body", "attachment": "mesh", "blend": "additive" },
        { "name": "link", "bone": "body", "attachment": "linked" }
      ],
      "skins": {
        "default": {
          "body": {
            "mesh": {
              "type": "mesh",
              "path": "box",
              "uvs": [0, 0, 0, 1, 1, 1, 1, 0],
              "triangles": [0, 1, 2, 0, 2, 3],
              "vertices": [0, 0, 0, 1, 1, 1, 1, 0]
            },
            "linked": {
              "type": "linkedmesh",
              "parent": "mesh",
              "path": "box2",
              "deform": true,
              "color": "ff0000ff"
            }
          }
        }
      },
      "events": { "step": { "int": 2, "float": 3.5, "string": "s" } },
      "animations": {
        "act": {
          "bones": {
            "body": {
              "rotate": [
                { "time": 0, "angle": 0 },
                { "time": 1, "angle": 90 }
              ]
            }
          },
          "ffd": {
            "default": {
              "body": {
                "mesh": [
                  { "time": 0, "vertices": [0, 0] },
                  { "time": 1, "vertices": [4, 6] }
                ]
              }
            }
          },
          "events": [
            { "time": 0.5, "name": "step", "int": 7, "float": 8.5, "string": "x" }
          ]
        }
      }
    }
    """;

    private const string NegativeFfdOffsetJson = """
    {
      "skeleton": { "spine": "2.1.25" },
      "bones": [ { "name": "root" } ],
      "slots": [ { "name": "body", "bone": "root", "attachment": "mesh" } ],
      "skins": {
        "default": {
          "body": {
            "mesh": {
              "type": "mesh",
              "path": "box",
              "uvs": [0, 0, 0, 1, 1, 1, 1, 0],
              "triangles": [0, 1, 2, 0, 2, 3],
              "vertices": [0, 0, 0, 1, 1, 1, 1, 0]
            }
          }
        }
      },
      "animations": {
        "act": {
          "ffd": {
            "default": {
              "body": {
                "mesh": [
                  { "time": 0, "offset": -1, "vertices": [0, 0] }
                ]
              }
            }
          }
        }
      }
    }
    """;

    [TestMethod]
    public void Read_Json21_SupportsAdditiveSlotMeshLinkedMeshAndEvents()
    {
        var result = JsonSkelReader21.Read(Json, Atlas.Parse(AtlasText));
        var data = result.Data;
        Assert.AreEqual("2.1.25", result.Version);
        Assert.AreEqual("h", result.Hash);
        Assert.AreEqual(10f, data.Width, 1e-5f);
        Assert.AreEqual(20f, data.Height, 1e-5f);
        Assert.AreEqual(1, data.LinkedMeshes);
        Assert.AreEqual(1, data.Slots[0].Blend, "additive slot");

        var parent = data.Skins["default"]["body"]["mesh"];
        var linked = data.Skins["default"]["body"]["linked"];
        Assert.AreEqual(2, parent.Type);
        Assert.AreEqual(2, linked.Type);
        Assert.AreEqual(parent.Page, linked.Page);
        CollectionAssert.AreEqual(parent.Vertices, linked.Vertices);
        CollectionAssert.AreEqual(parent.Triangles, linked.Triangles);
        CollectionAssert.AreNotEqual(parent.Uvs, linked.Uvs, "linked mesh uses its own region UVs");
        Assert.AreEqual(1f, linked.Color[0], 1e-5f);
        Assert.AreEqual(1f, linked.Color[3], 1e-5f);

        Assert.AreEqual(1, data.Events.Count);
        Assert.AreEqual("step", data.Events[0].Name);
        Assert.AreEqual(2, data.Events[0].Int);
        Assert.AreEqual(3.5f, data.Events[0].Float, 1e-5f);
        Assert.AreEqual("s", data.Events[0].String);

        var animation = data.Animations["act"];
        Assert.AreEqual(1f, animation.Duration, 1e-5f);
        Assert.AreEqual(1, animation.Events!.Count);
        Assert.AreEqual(0.5f, animation.Events[0].T, 1e-5f);
        Assert.AreEqual(7, animation.Events[0].Int);
        Assert.AreEqual(8.5f, animation.Events[0].Float, 1e-5f);
        Assert.AreEqual("x", animation.Events[0].String);
        Assert.AreEqual(2, animation.Ffd!.Count, "parent mesh and inherited linked mesh");
        var linkedFfd = animation.Ffd.Single(f => f.Attachment == "linked");
        Assert.AreEqual("default", linkedFfd.Skin);
        CollectionAssert.AreEqual(new[] { 0f, 0f, 0f, 1f, 1f, 1f, 1f, 0f }, linkedFfd.Frames[0].V);
        CollectionAssert.AreEqual(new[] { 4f, 6f, 0f, 1f, 1f, 1f, 1f, 0f }, linkedFfd.Frames[1].V);
    }

    [TestMethod]
    public void Read_Json21_NegativeFfdOffset_ThrowsInvalidDataException()
    {
        var error = Assert.ThrowsException<InvalidDataException>(
            () => JsonSkelReader21.Read(NegativeFfdOffsetJson, Atlas.Parse(AtlasText)));
        StringAssert.Contains(error.Message, "act");
        StringAssert.Contains(error.Message, "body");
        StringAssert.Contains(error.Message, "mesh");
    }
}
