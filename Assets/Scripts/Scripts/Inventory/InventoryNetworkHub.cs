
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

public class InventoryNetworkHub :
    MonoBehaviourPunCallbacks,
    IOnEventCallback,
    IInventoryBackend
{
    private const byte RequestEvent = 101;
    private const string KeyPrefix = "inv:";

    private enum Op
    {
        Add = 0,
        Remove = 1,
        Clear = 2,
        RemoveSlot = 3
    }

    private readonly Dictionary<string, InventoryContainer> shared =
        new Dictionary<string, InventoryContainer>();

    private bool collected;

    public bool Routes => PhotonNetwork.InRoom;

    // ---------------- Setup ----------------

    private void Start()
    {
        if (collected)
            return;

        collected = true;

        foreach (InventoryContainer c in
                 GetComponentsInChildren<InventoryContainer>())
        {
            if (!c.IsShared)
                continue;

            if (InventoryContainer.Get(c.Id) != c)
                continue;

            shared[c.Id] = c;
            c.SetBackend(this);

            Debug.Log(
                $"[InventoryNetworkHub] Registered shared container '{c.Id}'",
                c);
        }

        if (PhotonNetwork.InRoom)
            SyncFromRoom();
    }

    public override void OnJoinedRoom()
    {
        SyncFromRoom();
    }

    private void SyncFromRoom()
    {
        if (!PhotonNetwork.InRoom)
            return;

        var props = PhotonNetwork.CurrentRoom.CustomProperties;

        foreach (var pair in shared)
        {
            if (props.TryGetValue(
                KeyPrefix + pair.Key,
                out object value))
            {
                pair.Value.ApplyState((string)value);
            }
            else
            {
                // Keep Inspector defaults for a new room.
                if (PhotonNetwork.IsMasterClient)
                    Publish(pair.Value);
            }
        }
    }

    // ---------------- Receiving ----------------

    public override void OnRoomPropertiesUpdate(
        ExitGames.Client.Photon.Hashtable changed)
    {
        if (PhotonNetwork.IsMasterClient)
            return;

        foreach (var pair in shared)
        {
            if (changed.TryGetValue(
                KeyPrefix + pair.Key,
                out object value))
            {
                pair.Value.ApplyState((string)value);
            }
        }
    }

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code != RequestEvent ||
            !PhotonNetwork.IsMasterClient)
            return;

        object[] data = (object[])photonEvent.CustomData;

        string id = (string)data[0];
        Op op = (Op)(int)data[1];
        string itemId = (string)data[2];
        int amount = (int)data[3];
        int index = (int)data[4];

        if (!shared.TryGetValue(
            id,
            out InventoryContainer container))
            return;

        ItemData item = string.IsNullOrEmpty(itemId)
            ? null
            : ItemDatabase.Get(itemId);

        switch (op)
        {
            case Op.Add:
                container.AddLocal(item, amount);
                break;

            case Op.Remove:
                container.RemoveLocal(item, amount);
                break;

            case Op.Clear:
                container.ClearLocal();
                break;

            case Op.RemoveSlot:
                container.RemoveFromSlotLocal(index, amount);
                break;
        }

        Publish(container);
    }

    // ---------------- IInventoryBackend ----------------

    public int Add(
        InventoryContainer c,
        ItemData item,
        int amount)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            int leftover = c.AddLocal(item, amount);

            Publish(c);

            return leftover;
        }

        Send(c, Op.Add, item, amount, 0);

        return 0;
    }

    public bool Remove(
        InventoryContainer c,
        ItemData item,
        int amount)
    {
        if (item == null ||
            amount < 0 ||
            c.Count(item) < amount)
            return false;

        if (PhotonNetwork.IsMasterClient)
        {
            bool ok = c.RemoveLocal(item, amount);

            if (ok)
                Publish(c);

            return ok;
        }

        Send(c, Op.Remove, item, amount, 0);

        return true;
    }

    public void Clear(InventoryContainer c)
    {
        if (PhotonNetwork.IsMasterClient)
        {
            c.ClearLocal();

            Publish(c);

            return;
        }

        Send(c, Op.Clear, null, 0, 0);
    }

    public int RemoveFromSlot(
        InventoryContainer c,
        int index,
        int amount)
    {
        if (index < 0 ||
            index >= c.Items.Count ||
            amount <= 0)
            return 0;

        ItemEntry entry = c.Items[index];

        if (entry == null ||
            entry.itemData == null ||
            entry.amount <= 0)
            return 0;

        if (PhotonNetwork.IsMasterClient)
        {
            int removed =
                c.RemoveFromSlotLocal(index, amount);

            if (removed > 0)
                Publish(c);

            return removed;
        }

        int expected = Mathf.Min(amount, entry.amount);

        Send(c, Op.RemoveSlot, null, amount, index);

        return expected;
    }

    // ---------------- Sending ----------------

    private static void Send(
        InventoryContainer c,
        Op op,
        ItemData item,
        int amount,
        int index)
    {
        object[] data =
        {
            c.Id,
            (int)op,
            item != null ? item.Id : "",
            amount,
            index
        };

        PhotonNetwork.RaiseEvent(
            RequestEvent,
            data,
            new RaiseEventOptions
            {
                Receivers = ReceiverGroup.MasterClient
            },
            SendOptions.SendReliable);
    }

    private static void Publish(InventoryContainer c)
    {
        if (!PhotonNetwork.InRoom)
            return;

        PhotonNetwork.CurrentRoom.SetCustomProperties(
            new ExitGames.Client.Photon.Hashtable
            {
                {
                    KeyPrefix + c.Id,
                    c.Serialize()
                }
            });
    }
}
