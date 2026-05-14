import 'package:flutter/material.dart';
import 'package:tender_ai/core/models/chat_message.dart';
import 'package:tender_ai/core/models/chat_result.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/chat_service.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/storage/chat_cache.dart';
import 'package:tender_ai/features/chat/chat_bubble.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/main.dart';

class ChatScreen extends StatefulWidget {
  const ChatScreen({super.key});

  @override
  State<ChatScreen> createState() => _ChatScreenState();
}

class _ChatScreenState extends State<ChatScreen> {
  final _chatService = ChatService();
  final _chatCache = ChatCache.instance;
  final _searchService = SearchService();

  final _textController = TextEditingController();
  final _scrollController = ScrollController();

  List<SearchProfile> _profiles = [];
  SearchProfile? _activeProfile;
  List<ChatMessage> _history = [];
  bool _isSending = false;
  int _historyLoadSeq = 0;

  @override
  void initState() {
    super.initState();
    selectedProfileIdNotifier.addListener(_onProfileChanged);
    _loadProfilesAndHistory();
  }

  @override
  void dispose() {
    selectedProfileIdNotifier.removeListener(_onProfileChanged);
    _textController.dispose();
    _scrollController.dispose();
    super.dispose();
  }

  Future<void> _loadProfilesAndHistory() async {
    final profiles = await _searchService.getProfiles();
    if (!mounted) return;
    final id = selectedProfileIdNotifier.value;
    final SearchProfile? active = profiles.isEmpty
        ? null
        : (id != null
            ? profiles.firstWhere((p) => p.id == id, orElse: () => profiles.first)
            : profiles.first);
    setState(() {
      _profiles = profiles;
      _activeProfile = active;
    });
    if (active != null) {
      await _loadHistoryFor(active.id!);
    }
  }

  void _onProfileChanged() async {
    final id = selectedProfileIdNotifier.value;
    if (id == null || _profiles.isEmpty) return;
    final profile = _profiles.firstWhere(
      (p) => p.id == id,
      orElse: () => _profiles.first,
    );
    setState(() => _activeProfile = profile);
    await _loadHistoryFor(profile.id!);
  }

  Future<void> _loadHistoryFor(String profileId) async {
    final seq = ++_historyLoadSeq;
    // Мгновенный путь — память кэша
    final cached = _chatCache.getCached(profileId);
    if (cached != null) {
      setState(() => _history = cached);
      _scrollToBottom();
      return;
    }
    // Промах кэша — асинхронно с диска
    final history = await _chatCache.load(profileId);
    if (!mounted || seq != _historyLoadSeq) return;
    setState(() => _history = history);
    _scrollToBottom();
  }

  void _scrollToBottom() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (_scrollController.hasClients) {
        _scrollController.animateTo(
          _scrollController.position.maxScrollExtent,
          duration: const Duration(milliseconds: 200),
          curve: Curves.easeOut,
        );
      }
    });
  }

  Future<void> _sendMessage() async {
    final text = _textController.text.trim();
    if (text.isEmpty || _activeProfile == null || _isSending) return;

    final userMsg = ChatMessage(role: 'user', content: text);
    setState(() {
      _history = [..._history, userMsg];
      _isSending = true;
      _textController.clear();
    });
    _scrollToBottom();

    try {
      // история без только что добавленного, обрезанная до последних 20
      final priorHistory = _history.sublist(0, _history.length - 1);
      final trimmedHistory = priorHistory.length > 20
          ? priorHistory.sublist(priorHistory.length - 20)
          : priorHistory;

      final result = await _chatService.sendMessage(
        profileId: _activeProfile!.id!,
        message: text,
        history: trimmedHistory,
      );

      if (!mounted) return;

      if (!result.isSuccess) {
        _showErrorSnack(result);
        return;
      }

      final action = result.data!;
      final assistantMsg = ChatMessage(
        role: 'assistant',
        content: action.reply,
        filtersSummary: action.appliedFiltersSummary,
        noResults: action.noResults,
      );
      setState(() => _history = [..._history, assistantMsg]);
      _chatCache.save(_activeProfile!.id!, _history);

      if (!mounted) return;
      _scrollToBottom();

      if (action.scores != null && action.scores!.isNotEmpty) {
        personalScoresNotifier.value = {
          for (final s in action.scores!) s.tenderId: s,
        };
      }

      if (action.profileUpdated) {
        feedReloadNotifier.value++;
      }
    } catch (e) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('Не удалось обработать ответ: $e')),
      );
    } finally {
      if (mounted) setState(() => _isSending = false);
    }
  }

  void _showErrorSnack(ChatResult result) {
    final text = result.message ?? 'Что-то пошло не так';
    SnackBarAction? action;
    if (result.errorKind == ChatErrorKind.dailyLimit) {
      action = SnackBarAction(
        label: 'Pro',
        onPressed: () {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(content: Text('Pro-подписка скоро будет доступна')),
          );
        },
      );
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text(text), action: action),
    );
  }

  Future<void> _clearHistory() async {
    if (_activeProfile == null) return;
    _chatCache.clear(_activeProfile!.id!);
    setState(() => _history = []);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: Text(_activeProfile?.name ?? 'Чат'),
        actions: [
          if (_history.isNotEmpty)
            IconButton(
              icon: const Icon(Icons.delete_outline),
              tooltip: 'Очистить историю',
              onPressed: _clearHistory,
            ),
        ],
      ),
      body: Column(
        children: [
          Expanded(
            child: _history.isEmpty
                ? const Center(
                    child: Padding(
                      padding: EdgeInsets.all(24),
                      child: Text(
                        'Опиши что ищешь — например, "Поставка продуктов в Москве до 2 миллионов"',
                        textAlign: TextAlign.center,
                        style: TextStyle(color: Colors.grey),
                      ),
                    ),
                  )
                : ListView.builder(
                    controller: _scrollController,
                    padding: const EdgeInsets.symmetric(vertical: 8),
                    itemCount: _history.length,
                    itemBuilder: (context, i) {
                      final msg = _history[i];
                      return Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          ChatBubble(message: msg),
                          if (msg.role == 'assistant' && msg.filtersSummary != null)
                            _FiltersAppliedPlate(summary: msg.filtersSummary!),
                          if (msg.role == 'assistant' && msg.noResults)
                            const _NoResultsPlate(),
                        ],
                      );
                    },
                  ),
          ),
          if (_isSending)
            const Padding(
              padding: EdgeInsets.all(8),
              child: Align(
                alignment: Alignment.centerLeft,
                child: Padding(
                  padding: EdgeInsets.only(left: 16),
                  child: CircularProgressIndicator(strokeWidth: 2),
                ),
              ),
            ),
          SafeArea(
            child: Padding(
              padding: const EdgeInsets.all(8),
              child: Row(
                children: [
                  Expanded(
                    child: TextField(
                      controller: _textController,
                      maxLength: 250,
                      decoration: const InputDecoration(
                        hintText: 'Сообщение...',
                        border: OutlineInputBorder(),
                        counterText: '',
                      ),
                      onSubmitted: (_) => _sendMessage(),
                    ),
                  ),
                  const SizedBox(width: 8),
                  IconButton.filled(
                    icon: const Icon(Icons.send),
                    onPressed: _isSending ? null : _sendMessage,
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _FiltersAppliedPlate extends StatelessWidget {
  const _FiltersAppliedPlate({required this.summary});
  final String summary;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 4, 80, 8),
      child: Container(
        padding: const EdgeInsets.fromLTRB(10, 8, 12, 8),
        decoration: BoxDecoration(
          color: context.pal.accent.withValues(alpha: 0.10),
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: context.pal.accent.withValues(alpha: 0.25)),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.auto_awesome, size: 14, color: context.pal.accent2),
            const SizedBox(width: 8),
            Flexible(
              child: Text(
                'Применил фильтры: $summary',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w600,
                  color: context.pal.accent2,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _NoResultsPlate extends StatelessWidget {
  const _NoResultsPlate();

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 4, 80, 8),
      child: Container(
        padding: const EdgeInsets.fromLTRB(10, 8, 12, 8),
        decoration: BoxDecoration(
          color: context.pal.gold.withValues(alpha: 0.10),
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: context.pal.gold.withValues(alpha: 0.30)),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(Icons.warning_amber_rounded, size: 14, color: context.pal.gold),
            const SizedBox(width: 8),
            Flexible(
              child: Text(
                'Таких тендеров нет — фильтры не применены',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w600,
                  color: context.pal.gold,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
