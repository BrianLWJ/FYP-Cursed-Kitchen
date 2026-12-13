using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Photon.Pun;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Bakes a NavMesh over the generated map each time it is built, so the enemies can walk it.
/// Needs the "AI Navigation" package. It is used through reflection, so this script still compiles
/// if the package is missing (you get an error message instead).
///
/// Works in BUILDS: it bakes from the physics colliders by default (no Read/Write needed on the meshes)
/// and falls back to the render meshes if that gives an empty NavMesh.
/// </summary>
public class RuntimeNavMeshBaker : MonoBehaviour
{
    public enum GeometrySource
    {
        PhysicsColliders,
        RenderMeshes
    }

    [SerializeField] private ModularProceduralMapGenerator generator;

    [Tooltip("In a Photon room only the master's enemies walk, so other clients can skip baking.")]
    [SerializeField] private bool bakeOnlyOnMaster = false;

    [Tooltip("Layers that are baked. Untick Player so players don't carve holes in the NavMesh.")]
    [SerializeField] private LayerMask bakeMask = ~0;

    [Tooltip("PhysicsColliders: the floor and walls need Colliders (works in builds with no setup).\n" +
             "RenderMeshes: every room mesh needs Read/Write enabled, or a build bakes nothing.")]
    [SerializeField] private GeometrySource preferredGeometry = GeometrySource.PhysicsColliders;

    /// <summary>False while a bake is pending. EnemySpawner waits for this.</summary>
    public bool IsReady { get; private set; } = true;

    /// <summary>True when the last bake produced a real NavMesh.</summary>
    public bool HasNavMesh { get; private set; }

    private Component surface;
    private Type surfaceType;
    private MethodInfo buildMethod;

    private void OnEnable()
    {
        if (generator != null) generator.MapGenerated += OnMapGenerated;
    }

    private void OnDisable()
    {
        if (generator != null) generator.MapGenerated -= OnMapGenerated;
    }

    private void OnMapGenerated(IReadOnlyList<ModularProceduralMapGenerator.RoomArea> rooms)
    {
        IsReady = false;
        StartCoroutine(Bake());
    }

    private IEnumerator Bake()
    {
        yield return null; // let the previous map finish being destroyed

        bool skip = bakeOnlyOnMaster && PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient;

        if (skip)
            Debug.Log("[NavMesh] Skipped: this player is not the master.", this);
        else
            BuildNow();

        IsReady = true;
    }

    private void BuildNow()
    {
        HasNavMesh = false;

        if (!EnsureSurface()) return;

        GeometrySource first = preferredGeometry;
        GeometrySource second = first == GeometrySource.PhysicsColliders
            ? GeometrySource.RenderMeshes
            : GeometrySource.PhysicsColliders;

        if (TryBake(first)) return;

        Debug.LogWarning($"[NavMesh] Baking from {first} gave an EMPTY NavMesh. Trying {second}.", this);

        if (TryBake(second)) return;

        Debug.LogError(
            "[NavMesh] The NavMesh is EMPTY, so enemies cannot walk. Check that: (1) the rooms' floors and walls have " +
            "Colliders, or their meshes have Read/Write enabled (needed in builds); (2) the Bake Mask includes the layers " +
            "of the rooms; (3) the 'AI Navigation' package is installed.", this);
    }

    private bool TryBake(GeometrySource source)
    {
        SetGeometry(source);

        try
        {
            buildMethod.Invoke(surface, null);
        }
        catch (Exception e)
        {
            Debug.LogError("[NavMesh] Baking failed: " + e.Message, this);
            return false;
        }

        NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
        HasNavMesh = triangulation.vertices.Length > 0;

        // This line shows up in the build's Player.log too.
        Debug.Log(
            $"[NavMesh] Baked from {source}: {triangulation.vertices.Length} vertices, " +
            $"{triangulation.indices.Length / 3} triangles.", this);

        return HasNavMesh;
    }

    private bool EnsureSurface()
    {
        if (surface != null && buildMethod != null) return true;

        surfaceType = Type.GetType("Unity.AI.Navigation.NavMeshSurface, Unity.AI.Navigation");

        if (surfaceType == null)
        {
            Debug.LogError(
                "[NavMesh] The 'AI Navigation' package is missing (or was stripped from the build). " +
                "Install it in Window > Package Manager > Unity Registry and add the link.xml file.", this);
            return false;
        }

        surface = gameObject.AddComponent(surfaceType);

        buildMethod = surfaceType.GetMethod(
            "BuildNavMesh", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        PropertyInfo layerMask = surfaceType.GetProperty("layerMask");
        if (layerMask != null)
            layerMask.SetValue(surface, bakeMask);

        return buildMethod != null;
    }

    private void SetGeometry(GeometrySource source)
    {
        PropertyInfo property = surfaceType.GetProperty("useGeometry");
        if (property == null) return;

        property.SetValue(
            surface,
            Enum.Parse(property.PropertyType,
                source == GeometrySource.PhysicsColliders ? "PhysicsColliders" : "RenderMeshes"));
    }
}