using System;
using TaoistMagicAcademy.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Hands;

// Runs before StoryPlayCheck enters play mode. No XR loader, scene mutation or
// action dispatch. Exercise the same pose conversion, joint filters and grip gate.
public static class HandPoseCheck
{
    public static void Run()
    {
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("[HandCheck] " + message);
        }
        static void Near(Vector3 value, Vector3 expected, string label)
            => Require(Vector3.Distance(value,expected) < .0005f, $"{label}: {value:F5} vs {expected:F5}");
        Require(XRHandJointID.Wrist.ToIndex() == 0 && XRHandJointID.Palm.ToIndex() == 1 &&
                XRHandJointID.ThumbTip.ToIndex() == 5 && XRHandJointID.IndexTip.ToIndex() == 10 &&
                XRHandJointID.MiddleTip.ToIndex() == 15 && XRHandJointID.RingTip.ToIndex() == 20 &&
                XRHandJointID.LittleTip.ToIndex() == 25 && XRHandJointID.EndMarker.ToIndex() == 26,
                "XR Hands joint order changed");
        foreach (var name in new[] { "SilkHand", "HandMagic" })
        {
            var shader = Resources.Load<Shader>("StoryProps/"+name);
            Require(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "Invalid shader: " + name);
        }

        const string model = "StoryProps/R01Hands/";
        var skins = Resources.LoadAll<Mesh>(model + "R01_Hands");
        Require(skins.Length == 2, "Expected two R01 meshes");
        foreach (string name in new[] { "R01_Left", "R01_Right" })
        {
            var mesh = Array.Find(skins, m => m.name == name);
            Require(mesh && mesh.bindposeCount == 26 && mesh.subMeshCount == 1 &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent) &&
                    mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendWeight),
                    name + " needs one complete textured XR skin");
            var bind = mesh.bindposes;
            Vector3 thumb = bind[5].inverse.GetColumn(3);
            Vector3 little = bind[25].inverse.GetColumn(3);
            Require((name == "R01_Left" ? 1 : -1) * (thumb.x-little.x) > .08f,
                    name + " mirrored incorrectly");
            for (int j=2; j<26; j++)
            {
                if (j%5 == 0) continue;
                Matrix4x4 bone = bind[j].inverse;
                Vector3 segment = (Vector3)bind[j+1].inverse.GetColumn(3) - (Vector3)bone.GetColumn(3);
                Require(Vector3.Dot(segment.normalized, bone.GetColumn(2)) > .999f,
                        name + " invalid +Z bind axis at joint " + j);
            }
        }
        foreach (string map in new[] { "Albedo", "MetalRough", "Normal" })
        {
            var texture = Resources.Load<Texture2D>(model + map);
            Require(texture && texture.mipmapCount > 1 && texture.isDataSRGB == (map == "Albedo"),
                    "Invalid R01 mipmaps or colour space for " + map);
        }

        var root = new GameObject("Hand alignment test") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var detector = root.AddComponent<TaoistHandPoseDetector>();
            root.transform.SetPositionAndRotation(new Vector3(-.12f, .31f, .57f),Quaternion.Euler(0,37,0));
            var space = new GameObject("Camera Offset").transform;
            space.SetParent(root.transform, false);
            var q = Quaternion.Euler(-18, 13, -32);
            var r = new Vector3(.18f,-.09f,.54f);
            var l = new Vector3(-.18f,-.09f,.54f);
            Pose Right(bool pinch, bool brush = false) => TaoistHandPoseDetector.PreviewPalm(r, q, true, pinch, brush);
            Pose Left(bool pinch) => TaoistHandPoseDetector.PreviewPalm(l, q, false, pinch);
            foreach (float height in new[] { 0f, 1.6f })
            {
                space.localPosition = Vector3.up*height;
                detector.PreviewTrackingGap(.25f);
                detector.PreviewHands(Right(true),Left(true),true,true,trackingSpace:space);
                Require(!detector.IsRightPinching && !detector.IsLeftPinching, "Acquired a closed hand as a new grasp");
                detector.PreviewHands(Right(false),Left(false),trackingSpace:space);
                Near(detector.RightIndexTipPose.position,space.TransformPoint(r),"right tip");
                Near(detector.LeftIndexTipPose.position,space.TransformPoint(l),"left tip");
                Near(detector.RightPalmNormal,space.rotation*q*Vector3.down,"palm orientation");
                var axis = space.rotation*q*Vector3.right;
                Require(Vector3.Dot(axis,detector.RightIndexTipPose.position-detector.RightPalmPose.position) < -.03f &&
                        Vector3.Dot(axis,detector.LeftIndexTipPose.position-detector.LeftPalmPose.position) > .03f,
                        "Handedness or finger mirroring");
                detector.PreviewHands(Right(true),Left(false),true,trackingSpace:space);
                Require(detector.IsRightPinching && !detector.IsLeftPinching, "Independent grips");
                Near(detector.RightPinchPoint,space.TransformPoint(r),"right grip");
                detector.PreviewHands(Right(true),Left(true),true,true,trackingSpace:space);
                Require(detector.IsRightPinching && detector.IsLeftPinching, "Two-hand grasp");
                Near(detector.LeftPinchPoint,space.TransformPoint(l),"left grip");
                detector.PreviewTrackingGap(.04f);
                Require(detector.IsRightPinching && detector.IsLeftPinching, "Brief occlusion released grip");
                detector.PreviewTrackingGap(.23f);
                Require(!detector.IsRightHandTracked && !detector.IsLeftHandTracked &&
                        !detector.IsRightPinching && !detector.IsLeftPinching, "Lost hands remained active");
                detector.PreviewHands(Right(true),Left(true),true,true,trackingSpace:space);
                Require(!detector.IsRightPinching && !detector.IsLeftPinching, "Tracking recovery grabbed an object");
                detector.PreviewHands(Right(false,true),Left(false),brush:true,trackingSpace:space);
                Require(detector.IsRightSwordFinger, "Paired-finger brush");
                Near(detector.RightIndexTipPose.position,space.TransformPoint(r),"brush tip");
            }
            Debug.Log("[HandCheck] Passed two origin heights, mirrored tips, palm normals, bilateral pinch, brush, loss and rearm.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
