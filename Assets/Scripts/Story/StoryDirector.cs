using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    /// <summary>
    /// 对话节点、物品发放和界面状态。不改时间缩放，关卡重开时由 OfficeSession 清掉本局进度。
    /// </summary>
    [DisallowMultipleComponent]
    public class StoryDirector : MonoBehaviour
    {
        public static StoryDirector Active { get; private set; }
        public static bool BlocksWorldUse { get; private set; }
        public static event Action<string> DialogueCompleted;

        public StoryUiTheme theme;
        public OfficeSession session;

        readonly HashSet<string> completed = new HashSet<string>();
        readonly HashSet<string> owned = new HashSet<string>();

        StoryView view;
        StoryConversation conversation;
        StoryNode current;
        bool lineVisible;
        bool itemVisible;
        bool resumeArmed;
        string resumeNodeId = "";
        bool closingItem;
        float lineFade;
        float itemFade;

        public bool LineVisible => lineVisible;
        public bool ItemVisible => itemVisible;
        public bool BlockerActive => view != null && view.BlockerActive;
        public string Speaker => view != null ? view.Speaker : "";
        public string Body => view != null ? view.Body : "";
        public string ContinueLabel => view != null ? view.ContinueLabel : "";
        public string ItemBanner => view != null ? view.ItemBanner : "";
        public string ItemTitle => view != null ? view.ItemTitle : "";
        public string ItemBody => view != null ? view.ItemBody : "";
        public string PromptText => view != null ? view.PromptText : "";

        void Awake()
        {
            if (session == null)
                session = FindObjectOfType<OfficeSession>();
            view = new StoryView(transform, theme, PressContinue, PressCloseItem);
            SetModal(false);
        }

        void OnEnable()
        {
            Active = this;
        }

        void OnDisable()
        {
            if (Active == this)
                Active = null;
            BlocksWorldUse = false;
        }

        void OnDestroy()
        {
            if (view != null)
                view.Dispose();
        }

        void Update()
        {
            TickFade();
            RefreshPrompt();
        }

        void TickFade()
        {
            if (view == null)
                return;
            float duration = theme != null ? Mathf.Max(0.01f, theme.fadeSeconds) : 0.12f;
            float step = Time.deltaTime / duration;
            if (lineVisible)
                lineFade = Mathf.MoveTowards(lineFade, 1f, step);
            if (itemVisible)
                itemFade = Mathf.MoveTowards(itemFade, 1f, step);
            else
                itemFade = 0f;
            view.SetLinePresentation(lineVisible ? Mathf.Max(lineFade, 0.01f) : 0f, (1f - lineFade) * 10f);
            view.SetItemPresentation(itemVisible ? Mathf.Max(itemFade, 0.01f) : 0f, (1f - itemFade) * 8f);
        }

        public static void ResetActiveRun()
        {
            if (Active != null)
                Active.ResetRun();
        }

        public void ResetRun()
        {
            completed.Clear();
            owned.Clear();
            conversation = null;
            current = null;
            resumeArmed = false;
            resumeNodeId = "";
            lineVisible = false;
            itemVisible = false;
            lineFade = 0f;
            itemFade = 0f;
            if (view != null)
                view.HideAll();
            SetModal(false);
        }

        public bool IsCompleted(string conversationId)
        {
            return !string.IsNullOrEmpty(conversationId) && completed.Contains(conversationId);
        }

        public bool Owns(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && owned.Contains(itemId);
        }

        public void BeginConversation(StoryConversation next)
        {
            if (next == null || lineVisible || itemVisible)
                return;
            conversation = next;
            lineFade = 0f;
            EnterNode(next.startNodeId);
        }

        public bool PresentPickup(StoryItemDefinition item)
        {
            if (item == null || lineVisible || itemVisible)
                return false;
            resumeArmed = false;
            resumeNodeId = "";
            bool first = TryAcquire(item);
            ShowItem(item, first);
            return true;
        }

        public void PressContinue()
        {
            if (!lineVisible || itemVisible || current == null)
                return;

            StoryNode next = conversation != null ? conversation.Find(current.nextNodeId) : null;
            if (next == null || next.kind == StoryNodeKind.End)
            {
                Complete();
                return;
            }

            EnterNode(next.nodeId);
        }

        public void PressCloseDialogue()
        {
            if (!lineVisible)
                return;
            conversation = null;
            current = null;
            resumeArmed = false;
            resumeNodeId = "";
            lineVisible = false;
            lineFade = 0f;
            if (view != null)
                view.HideLine();
            SetModal(itemVisible);
        }

        public void PressCloseItem()
        {
            if (!itemVisible || closingItem)
                return;

            closingItem = true;
            bool resume = resumeArmed;
            string next = resumeNodeId;
            resumeArmed = false;
            resumeNodeId = "";
            itemVisible = false;
            if (view != null)
                view.HideItem();
            SetModal(lineVisible);

            if (resume)
                EnterNode(next);
            closingItem = false;
        }

        void EnterNode(string nodeId)
        {
            StoryNode node = conversation != null ? conversation.Find(nodeId) : null;
            if (node == null || node.kind == StoryNodeKind.End)
            {
                Complete();
                return;
            }

            if (node.kind == StoryNodeKind.ShowItem)
            {
                OpenItemNode(node);
                return;
            }

            current = node;
            lineVisible = true;
            bool last = IsTerminal(node);
            if (view != null)
                view.ShowLine(node.speakerName, node.body, node.portrait, last ? "结束" : "继续");
            SetModal(true);
        }

        void OpenItemNode(StoryNode node)
        {
            resumeArmed = true;
            resumeNodeId = node.nextNodeId;
            current = node;
            lineVisible = false;
            if (view != null)
                view.HideLine();
            bool first = TryAcquire(node.item);
            ShowItem(node.item, first);
        }

        void ShowItem(StoryItemDefinition item, bool obtained)
        {
            itemVisible = true;
            if (view != null)
                view.ShowItem(item, obtained);
            SetModal(true);
        }

        bool TryAcquire(StoryItemDefinition item)
        {
            if (item == null || string.IsNullOrEmpty(item.itemId))
                return false;
            if (owned.Contains(item.itemId))
                return false;
            owned.Add(item.itemId);
            return true;
        }

        bool IsTerminal(StoryNode node)
        {
            if (node == null || conversation == null)
                return true;
            StoryNode next = conversation.Find(node.nextNodeId);
            return next == null || next.kind == StoryNodeKind.End;
        }

        void Complete()
        {
            string id = conversation != null ? conversation.conversationId : "";
            conversation = null;
            current = null;
            resumeArmed = false;
            resumeNodeId = "";
            lineVisible = false;
            itemVisible = false;
            if (view != null)
                view.HideAll();
            SetModal(false);

            if (string.IsNullOrEmpty(id) || completed.Contains(id))
                return;
            completed.Add(id);
            DialogueCompleted?.Invoke(id);
        }

        void SetModal(bool open)
        {
            BlocksWorldUse = open;
            if (view != null)
                view.SetBlocker(open);
        }

        void RefreshPrompt()
        {
            if (view == null)
                return;
            if (lineVisible || itemVisible || session == null || session.player == null || session.player.IsDead)
            {
                view.SetPrompt("");
                return;
            }

            if (session.player.IsCrouching && !string.IsNullOrEmpty(session.player.VaultPrompt))
            {
                view.SetPrompt("");
                return;
            }

            if (session.TalismanWouldConsumeInteract())
            {
                view.SetPrompt("");
                return;
            }

            IOfficeInteractable chosen = session.FindNearestInteractable();
            if (chosen is StoryNpc)
                view.SetPrompt("E  交互");
            else if (chosen is StoryPickup)
                view.SetPrompt("E  拾取");
            else
                view.SetPrompt("");
        }
    }
}
