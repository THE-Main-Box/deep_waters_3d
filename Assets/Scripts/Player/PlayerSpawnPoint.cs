using System;
using UnityEngine;

[RequireComponent(typeof(WorldRun))]
public sealed class PlayerSpawnPoint : MonoBehaviour
{
    public PlayerInputReader playerPrefab;
    public PlayerControl control;
    [Tooltip("Unique actor key in this world. Empty creates a new key per spawn.")]
    public string playerId;
    public WorldSpawn swimmer=new();
    public StructureSpawnPoint cabinSource;
    public bool startInside=true;
    public int cabinNode;
    public Vector3 cabinPosition=new(0,-1.65f,3);
    public float cabinYaw;
    public PlayerIdentity Actor {get;private set;}
    public PlayerInputReader Player=>Actor?Actor.GetComponent<PlayerInputReader>():null;
    WorldRun run;

    void OnEnable()
    {
        run=GetComponent<WorldRun>();
        run.Loaded+=Spawn;
        run.Stopping+=Clear;
        if(run.ActiveProfile) Spawn();
    }
    void OnDisable()
    {
        run.Loaded-=Spawn;
        run.Stopping-=Clear;
        Clear();
    }
    void Clear(){PlayerFactory.Despawn(Actor);Actor=null;}
    void Spawn()
    {
        foreach(var point in GetComponents<PlayerSpawnPoint>())
        {
            if(point==this || !point.Actor) continue;
            if(!string.IsNullOrWhiteSpace(playerId) && point.Actor.Id==playerId)
                throw new InvalidOperationException("Duplicate Player Id "+playerId+". Choose another key.");
            if(control==PlayerControl.Local && point.Actor.IsLocal)
                throw new InvalidOperationException("Only one shared keyboard. Set additional Player Spawn Points to External.");
        }
        Actor=Create(cabinSource?cabinSource.Structure:null,startInside,cabinPosition);
    }
    internal void Commit(PlayerIdentity next,bool inside,Vector3 feet)
    {
        Clear();
        Actor=next;
        startInside=inside;
        cabinPosition=feet;
    }
    internal PlayerIdentity Create(StructureComponent structure,bool inside,Vector3 feet)
    {
        if(!playerPrefab || !playerPrefab.GetComponent<CharacterController>())
            throw new InvalidOperationException("Select a player prefab with CharacterController.");
        var old=cabinSource?cabinSource.Structure:null;
        var bounds=run.Envelope(run.ActiveProfile);
        Transform cabin=null;
        if(inside && structure)
        {
            var s=structure;
            if(cabinNode<0 || cabinNode>=s.Instance.Nodes.Count) throw new InvalidOperationException("Invalid cabin node.");
            cabin=s.InteriorNode(s.Instance.Nodes[cabinNode]);
        }
        var position=cabin?cabin.TransformPoint(feet):run.Resolve(swimmer);
        var rotation=cabin?cabin.rotation*Quaternion.Euler(0,cabinYaw,0):Quaternion.Euler(0,swimmer.yaw,0);
        var cc=playerPrefab.GetComponent<CharacterController>();
        Vector3 center=position+rotation*cc.center;
        Vector3 axis=Vector3.up*Mathf.Max(0,cc.height*.5f-cc.radius);
        if(!cabin && (!bounds.Contains(center+axis+Vector3.one*cc.radius) || !bounds.Contains(center-axis-Vector3.one*cc.radius)))
            throw new InvalidOperationException("Swimmer outside navigation limits.");
        if(cabin && !cabin.GetComponent<MeshFilter>().sharedMesh.bounds.Contains(feet+cc.center))
            throw new InvalidOperationException("Player outside the cabin. Adjust Cabin Position.");
        foreach(var hit in Physics.OverlapCapsule(center-axis,center+axis,cc.radius*.99f,~0,QueryTriggerInteraction.Ignore))
            if(!(old && old!=structure && hit.transform.IsChildOf(old.transform)) && !(Actor && hit.transform.IsChildOf(Actor.transform)))
                throw new InvalidOperationException("Player spawn obstructed. Check the cabin or swimmer offset.");
        return PlayerFactory.Spawn(playerPrefab,position,rotation,control,playerId,transform,cabin);
    }
}
