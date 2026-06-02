import 'package:flutter/material.dart';
import 'dart:convert';
import 'package:tender_ai/core/models/chat_action_result.dart';
import 'package:tender_ai/core/models/chat_message.dart';
import 'package:tender_ai/core/models/chat_result.dart';
import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/chat_service.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/storage/chat_cache.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:tender_ai/features/chat/chat_bubble.dart';
import 'package:tender_ai/main.dart';

/// Theme-aware palette — switches with light/dark/system.
class ChatPalette {
  final Color bg, surface, surface2, border, borderSoft;
  final Color ink, inkDim, inkMute;
  final Color accent, accent2, gold, green, red;
  const ChatPalette({
    required this.bg,
    required this.surface,
    required this.surface2,
    required this.border,
    required this.borderSoft,
    required this.ink,
    required this.inkDim,
    required this.inkMute,
    required this.accent,
    required this.accent2,
    required this.gold,
    required this.green,
    required this.red,
  });

  static ChatPalette of(BuildContext c) {
    final dark = Theme.of(c).brightness == Brightness.dark;
    if (dark) {
      return const ChatPalette(
        bg: Color(0xFF1F1F1F),
        surface: Color(0xFF262626),
        surface2: Color(0xFF2E2E2E),
        border: Color(0xFF333333),
        borderSoft: Color(0xFF2A2A2A),
        ink: Color(0xFFF5F5F7),
        inkDim: Color(0xFF9A9A9F),
        inkMute: Color(0xFF6F6F74),
        accent: Color(0xFF4F7CFF),
        accent2: Color(0xFF7BA0FF),
        gold: Color(0xFFFFB547),
        green: Color(0xFF3CCB7F),
        red: Color(0xFFFF6B6B),
      );
    }
    return const ChatPalette(
      bg: Color(0xFFFFFFFF),
      surface: Color(0xFFF7F7F8),
      surface2: Color(0xFFF2F2F4),
      border: Color(0xFFE5E5EA),
      borderSoft: Color(0xFFEFEFF2),
      ink: Color(0xFF1C1C1E),
      inkDim: Color(0xFF6B7280),
      inkMute: Color(0xFF9A9A9F),
      accent: Color(0xFF4F7CFF),
      accent2: Color(0xFF7BA0FF),
      gold: Color(0xFFE89923),
      green: Color(0xFF2BAA6A),
      red: Color(0xFFE53935),
    );
  }
}

class ChatScreen extends StatefulWidget {
  /// Профиль, активный в ленте на момент открытия чата. Передаётся, чтобы
  /// показать историю сразу — id профиля известен синхронно, без сетевого
  /// запроса списка профилей.
  final SearchProfile? initialProfile;
  const ChatScreen({super.key, this.initialProfile});

  @override
  State<ChatScreen> createState() => _ChatScreenState();
}

class _ChatScreenState extends State<ChatScreen> {
  final _chatService = ChatService();
  final _chatCache = ChatCache.instance;
  final _searchService = SearchService();

  final _textController = TextEditingController();
  final _scrollController = ScrollController();
  final _focusNode = FocusNode();

  List<SearchProfile> _profiles = [];
  SearchProfile? _activeProfile;
  List<ChatMessage> _history = [];
  bool _isSending = false;
  bool _isLoadingHistory = false;
  int _historyLoadSeq = 0;
  DateTime? _chatLimitResetAt;
  int? _chatDailyLimit;
  int? _chatLimitUsed;

  @override
  void initState() {
    super.initState();
    selectedProfileIdNotifier.addListener(_onProfileChanged);
    _textController.addListener(_onTextChanged);

    // Профиль уже известен (передан из ленты) — пробуем достать историю из
    // кэша синхронно. Если он прогрет, первый же кадр покажет весь диалог.
    _activeProfile = widget.initialProfile;
    final id = widget.initialProfile?.id ?? selectedProfileIdNotifier.value;
    if (id != null && selectedProfileIdNotifier.value != id) {
      selectedProfileIdNotifier.value = id;
    }
    final cached = id != null ? _chatCache.getCached(id) : null;
    if (cached != null) {
      _history = cached;
      _scrollToBottom(animate: false);
    } else {
      // Холодный кэш (или профиль ещё неизвестен) — покажем загрузку,
      // а не пустое приветствие, чтобы не мигало.
      _isLoadingHistory = true;
    }

    _loadProfilesAndHistory();
  }

  @override
  void dispose() {
    selectedProfileIdNotifier.removeListener(_onProfileChanged);
    _textController.removeListener(_onTextChanged);
    _textController.dispose();
    _scrollController.dispose();
    _focusNode.dispose();
    super.dispose();
  }

  void _onTextChanged() => setState(() {});

  Future<void> _loadProfilesAndHistory() async {
    // История зависит только от id профиля — грузим её сразу, не дожидаясь
    // сетевого запроса списка профилей.
    final knownId =
        widget.initialProfile?.id ?? selectedProfileIdNotifier.value;
    if (knownId != null && _chatCache.getCached(knownId) == null) {
      await _loadHistoryFor(knownId, animateScroll: false);
    }

    // Список профилей нужен только для шапки и переключения — грузим его
    // после истории, чтобы он её не блокировал.
    final profiles = await _searchService.getProfiles();
    if (!mounted) return;
    final id =
        widget.initialProfile?.id ?? selectedProfileIdNotifier.value ?? knownId;
    final SearchProfile? active = profiles.isEmpty
        ? null
        : (id != null
              ? profiles.firstWhere(
                  (p) => p.id == id,
                  orElse: () => profiles.first,
                )
              : profiles.first);
    setState(() {
      _profiles = profiles;
      _activeProfile = active;
    });

    // id заранее известен не был — историю ещё не грузили, делаем это сейчас.
    if (knownId == null) {
      if (active != null) {
        await _loadHistoryFor(active.id!, animateScroll: false);
      } else {
        setState(() => _isLoadingHistory = false);
      }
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

  Future<void> _loadHistoryFor(
    String profileId, {
    bool animateScroll = true,
  }) async {
    final seq = ++_historyLoadSeq;
    final cached = _chatCache.getCached(profileId);
    if (cached != null) {
      setState(() {
        _history = cached;
        _isLoadingHistory = false;
      });
      _scrollToBottom(animate: animateScroll);
      return;
    }
    if (!_isLoadingHistory) setState(() => _isLoadingHistory = true);
    final history = await _chatCache.load(profileId);
    if (!mounted || seq != _historyLoadSeq) return;
    setState(() {
      _history = history;
      _isLoadingHistory = false;
    });
    _scrollToBottom(animate: animateScroll);
  }

  void _scrollToBottom({bool animate = true}) {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!_scrollController.hasClients) return;
      final target = _scrollController.position.maxScrollExtent;
      if (animate) {
        _scrollController.animateTo(
          target,
          duration: const Duration(milliseconds: 200),
          curve: Curves.easeOut,
        );
      } else {
        _scrollController.jumpTo(target);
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
        if (result.errorKind == ChatErrorKind.dailyLimit) {
          setState(() {
            _chatLimitResetAt = result.resetAt;
            _chatDailyLimit = result.limit;
            _chatLimitUsed = result.used;
          });
        }
        _showErrorSnack(result);
        return;
      }

      if (_chatLimitResetAt != null) {
        setState(() {
          _chatLimitResetAt = null;
          _chatDailyLimit = null;
          _chatLimitUsed = null;
        });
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
        // _applyUpdatedFilters шлёт profileFiltersNotifier — он точечно
        // обновит нужный профиль и перезагрузит ленту. feedReloadNotifier
        // (полный reload списка профилей) тут лишний: список не менялся.
        _applyUpdatedFilters(action);
      }
    } catch (e) {
      if (!mounted) return;
      _showAuthSnack('Не удалось обработать ответ: $e');
    } finally {
      if (mounted) setState(() => _isSending = false);
    }
  }

  void _applyUpdatedFilters(ChatActionResult action) {
    final profileId = _activeProfile?.id;
    final filters = action.newFilters;
    if (profileId == null || filters == null) return;

    final parsedParams = jsonEncode(filters.toJson());
    _activeProfile!.parsedParams = parsedParams;

    final idx = _profiles.indexWhere((p) => p.id == profileId);
    if (idx != -1) {
      _profiles[idx].parsedParams = parsedParams;
    }

    if (selectedProfileIdNotifier.value != profileId) {
      selectedProfileIdNotifier.value = profileId;
    }

    profileFiltersNotifier.value = ProfileFiltersUpdate(
      profileId: profileId,
      parsedParams: parsedParams,
    );
  }

  void _showErrorSnack(ChatResult result) {
    final text = result.message ?? 'Что-то пошло не так';
    SnackBarAction? action;
    if (result.errorKind == ChatErrorKind.dailyLimit) {
      action = SnackBarAction(
        label: 'PRO',
        textColor: ChatPalette.of(context).gold,
        onPressed: () {
          _showAuthSnack('PRO-статус скоро будет доступен');
        },
      );
    }
    _showAuthSnack(text, snackAction: action);
  }

  void _showAuthSnack(String message, {SnackBarAction? snackAction}) {
    final p = ChatPalette.of(context);
    ScaffoldMessenger.of(context).showAppSnackBar(
      SnackBar(
        behavior: SnackBarBehavior.floating,
        backgroundColor: p.surface2,
        margin: const EdgeInsets.all(16),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        content: Row(
          children: [
            Icon(Icons.error_outline, color: p.red, size: 20),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                message,
                style: TextStyle(
                  color: p.ink,
                  fontFamily: 'Manrope',
                  fontWeight: FontWeight.w500,
                ),
              ),
            ),
          ],
        ),
        duration: const Duration(seconds: 2),
        action: snackAction,
      ),
    );
  }

  Future<void> _clearHistory() async {
    if (_activeProfile == null) return;
    final p = ChatPalette.of(context);

    final ok = await showDialog<bool>(
      context: context,
      barrierColor: Colors.black.withValues(alpha: 0.65),
      builder: (ctx) => Dialog(
        backgroundColor: p.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(20),
          side: BorderSide(color: p.border),
        ),
        child: Padding(
          padding: const EdgeInsets.fromLTRB(20, 22, 20, 16),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 56,
                height: 56,
                decoration: BoxDecoration(
                  color: p.red.withValues(alpha: 0.12),
                  shape: BoxShape.circle,
                  border: Border.all(color: p.red.withValues(alpha: 0.30)),
                ),
                child: Icon(Icons.delete_outline, color: p.red, size: 26),
              ),
              const SizedBox(height: 14),
              Text(
                'Очистить историю?',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 17,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                'Вся переписка с AI по этому профилю будет удалена.',
                textAlign: TextAlign.center,
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w500,
                  color: p.inkDim,
                  height: 1.4,
                ),
              ),
              const SizedBox(height: 20),
              Row(
                children: [
                  Expanded(
                    child: TextButton(
                      onPressed: () => Navigator.pop(ctx, false),
                      style: TextButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.surface2,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                          side: BorderSide(color: p.border),
                        ),
                      ),
                      child: Text(
                        'Отмена',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          color: p.ink,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: ElevatedButton(
                      onPressed: () => Navigator.pop(ctx, true),
                      style: ElevatedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 14),
                        backgroundColor: p.red,
                        foregroundColor: Colors.white,
                        elevation: 0,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                      ),
                      child: const Text(
                        'Удалить',
                        style: TextStyle(
                          fontFamily: 'Manrope',
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );

    if (ok != true) return;
    _chatCache.clear(_activeProfile!.id!);
    setState(() => _history = []);
  }

  // ─── BUILD ───────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final p = ChatPalette.of(context);
    final hasText = _textController.text.trim().isNotEmpty;
    final limitActive =
        _chatLimitResetAt?.toLocal().isAfter(DateTime.now()) ?? false;
    final canSend =
        hasText && _activeProfile != null && !_isSending && !limitActive;

    return Scaffold(
      backgroundColor: p.bg,
      body: SafeArea(
        child: Column(
          children: [
            _AppBar(
              p: p,
              activeProfileName: _activeProfile?.name,
              showClear: _history.isNotEmpty,
              onBack: () => Navigator.of(context).maybePop(),
              onClear: _clearHistory,
            ),
            Expanded(
              child: _isLoadingHistory
                  ? Center(child: CircularProgressIndicator(color: p.accent))
                  : _history.isEmpty
                  ? _EmptyState(p: p)
                  : ListView.builder(
                      controller: _scrollController,
                      padding: const EdgeInsets.symmetric(vertical: 12),
                      itemCount: _history.length + (_isSending ? 1 : 0),
                      itemBuilder: (context, i) {
                        if (i >= _history.length) {
                          return const TypingIndicator();
                        }
                        final msg = _history[i];
                        return Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            ChatBubble(message: msg),
                            if (msg.role == 'assistant' &&
                                msg.filtersSummary != null)
                              _FiltersAppliedPlate(
                                p: p,
                                summary: msg.filtersSummary!,
                              ),
                            if (msg.role == 'assistant' && msg.noResults)
                              _NoResultsPlate(p: p),
                          ],
                        );
                      },
                    ),
            ),
            _InputBar(
              limitBanner: _chatLimitResetAt == null
                  ? null
                  : _ChatLimitBanner(
                      p: p,
                      resetAt: _chatLimitResetAt!,
                      limit: _chatDailyLimit,
                      used: _chatLimitUsed,
                    ),
              p: p,
              controller: _textController,
              focusNode: _focusNode,
              canSend: canSend,
              isSending: _isSending,
              onSend: _sendMessage,
            ),
          ],
        ),
      ),
    );
  }
}

// ─── App bar ───────────────────────────────────────────────────────────────
class _AppBar extends StatelessWidget {
  const _AppBar({
    required this.p,
    required this.activeProfileName,
    required this.showClear,
    required this.onBack,
    required this.onClear,
  });
  final ChatPalette p;
  final String? activeProfileName;
  final bool showClear;
  final VoidCallback onBack;
  final VoidCallback onClear;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.fromLTRB(14, 8, 14, 12),
      decoration: BoxDecoration(
        color: p.bg,
        border: Border(bottom: BorderSide(color: p.borderSoft)),
      ),
      child: Row(
        children: [
          _IconBtn(p: p, icon: Icons.arrow_back_rounded, onTap: onBack),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Text(
                      'Помощник',
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 15,
                        fontWeight: FontWeight.w800,
                        letterSpacing: -0.2,
                        color: p.ink,
                      ),
                    ),
                    const SizedBox(width: 7),
                    Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 7,
                        vertical: 2,
                      ),
                      decoration: BoxDecoration(
                        gradient: LinearGradient(
                          begin: Alignment.topLeft,
                          end: Alignment.bottomRight,
                          colors: [p.accent, p.accent2],
                        ),
                        borderRadius: BorderRadius.circular(6),
                      ),
                      child: const Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Icon(
                            Icons.auto_awesome,
                            size: 9,
                            color: Colors.white,
                          ),
                          SizedBox(width: 3),
                          Text(
                            'AI',
                            style: TextStyle(
                              fontFamily: 'Manrope',
                              fontSize: 9,
                              fontWeight: FontWeight.w800,
                              color: Colors.white,
                              letterSpacing: 0.5,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                if (activeProfileName != null) ...[
                  const SizedBox(height: 2),
                  Text(
                    'Профиль: $activeProfileName',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 11,
                      fontWeight: FontWeight.w600,
                      color: p.inkDim,
                    ),
                  ),
                ],
              ],
            ),
          ),
          if (showClear)
            _IconBtn(p: p, icon: Icons.delete_outline, onTap: onClear),
        ],
      ),
    );
  }
}

class _IconBtn extends StatelessWidget {
  const _IconBtn({required this.p, required this.icon, required this.onTap});
  final ChatPalette p;
  final IconData icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Material(
      color: p.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: BorderSide(color: p.border),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: onTap,
        child: SizedBox(
          width: 40,
          height: 40,
          child: Icon(icon, size: 18, color: p.ink),
        ),
      ),
    );
  }
}

// ─── Empty state ───────────────────────────────────────────────────────────
class _EmptyState extends StatelessWidget {
  const _EmptyState({required this.p});
  final ChatPalette p;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 22, 16, 16),
      children: [
        // Welcome card
        Container(
          padding: const EdgeInsets.all(20),
          decoration: BoxDecoration(
            gradient: LinearGradient(
              begin: const Alignment(-1, -1),
              end: const Alignment(1, 1),
              colors: [
                p.accent.withValues(alpha: 0.14),
                p.gold.withValues(alpha: 0.04),
              ],
            ),
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: p.accent.withValues(alpha: 0.22)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Container(
                width: 48,
                height: 48,
                decoration: BoxDecoration(
                  gradient: LinearGradient(
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                    colors: [p.accent, p.accent2],
                  ),
                  borderRadius: BorderRadius.circular(14),
                  boxShadow: [
                    BoxShadow(
                      color: p.accent.withValues(alpha: 0.45),
                      blurRadius: 20,
                      offset: const Offset(0, 8),
                    ),
                  ],
                ),
                child: const Icon(
                  Icons.auto_awesome,
                  size: 22,
                  color: Colors.white,
                ),
              ),
              const SizedBox(height: 14),
              Text(
                'Привет! 👋',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 20,
                  fontWeight: FontWeight.w800,
                  letterSpacing: -0.3,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                'Опишите обычным языком, какие тендеры вы ищете — я подберу '
                'фильтры за вас и найду лучшие варианты в ленте.',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 13,
                  fontWeight: FontWeight.w500,
                  color: p.inkDim,
                  height: 1.5,
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 20),
        // Static, non-interactive examples
        Padding(
          padding: const EdgeInsets.fromLTRB(4, 0, 4, 10),
          child: Text(
            'НАПРИМЕР, ТАК',
            style: TextStyle(
              fontFamily: 'Manrope',
              fontSize: 10,
              fontWeight: FontWeight.w800,
              letterSpacing: 1.0,
              color: p.inkMute,
            ),
          ),
        ),
        _ExampleQuote(
          p: p,
          text:
              'Найди мне поставку серверов в Москве, '
              'бюджет до 5 миллионов, только 44-ФЗ',
        ),
        const SizedBox(height: 8),
        _ExampleQuote(
          p: p,
          text:
              'Покажи ремонт зданий в Красноярском крае с дедлайном после 1 июня',
        ),
      ],
    );
  }
}

class _ExampleQuote extends StatelessWidget {
  const _ExampleQuote({required this.p, required this.text});
  final ChatPalette p;
  final String text;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: p.borderSoft),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(Icons.format_quote_rounded, size: 16, color: p.accent2),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              text,
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 13,
                fontWeight: FontWeight.w500,
                fontStyle: FontStyle.italic,
                color: p.inkDim,
                height: 1.45,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ─── Plates ────────────────────────────────────────────────────────────────
class _FiltersAppliedPlate extends StatelessWidget {
  const _FiltersAppliedPlate({required this.p, required this.summary});
  final ChatPalette p;
  final String summary;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(52, 4, 48, 6),
      child: Container(
        padding: const EdgeInsets.fromLTRB(10, 8, 12, 8),
        decoration: BoxDecoration(
          color: p.accent.withValues(alpha: 0.10),
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: p.accent.withValues(alpha: 0.22)),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.auto_awesome, size: 13, color: p.accent2),
            const SizedBox(width: 8),
            Flexible(
              child: RichText(
                text: TextSpan(
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: p.accent2,
                    height: 1.4,
                  ),
                  children: [
                    const TextSpan(text: 'Применил фильтры: '),
                    TextSpan(
                      text: summary,
                      style: const TextStyle(fontWeight: FontWeight.w800),
                    ),
                  ],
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
  const _NoResultsPlate({required this.p});
  final ChatPalette p;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(52, 4, 48, 6),
      child: Container(
        padding: const EdgeInsets.fromLTRB(10, 8, 12, 8),
        decoration: BoxDecoration(
          color: p.gold.withValues(alpha: 0.10),
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: p.gold.withValues(alpha: 0.28)),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.warning_amber_rounded, size: 13, color: p.gold),
            const SizedBox(width: 8),
            Flexible(
              child: Text(
                'Таких тендеров нет — фильтры не применены',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 12,
                  fontWeight: FontWeight.w600,
                  color: p.gold,
                  height: 1.4,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _ChatLimitBanner extends StatelessWidget {
  const _ChatLimitBanner({
    required this.p,
    required this.resetAt,
    this.limit,
    this.used,
  });

  final ChatPalette p;
  final DateTime resetAt;
  final int? limit;
  final int? used;

  String _formatResetAt() {
    final local = resetAt.toLocal();
    final now = DateTime.now();
    final hh = local.hour.toString().padLeft(2, '0');
    final mm = local.minute.toString().padLeft(2, '0');
    final sameDay =
        local.year == now.year &&
        local.month == now.month &&
        local.day == now.day;
    return '${sameDay ? 'сегодня' : 'завтра'} в $hh:$mm';
  }

  @override
  Widget build(BuildContext context) {
    final usage = limit == null
        ? 'Free-лимит чата исчерпан'
        : 'Free-лимит: ${used ?? limit}/$limit сообщений';

    return Container(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
      decoration: BoxDecoration(
        color: p.gold.withValues(alpha: 0.12),
        borderRadius: BorderRadius.circular(13),
        border: Border.all(color: p.gold.withValues(alpha: 0.36)),
      ),
      child: Row(
        children: [
          Icon(Icons.lock_clock_rounded, size: 18, color: p.gold),
          const SizedBox(width: 9),
          Expanded(
            child: Text(
              '$usage. Сброс ${_formatResetAt()}. Без ограничений доступно для PRO-статуса.',
              style: TextStyle(
                fontFamily: 'Manrope',
                fontSize: 12,
                fontWeight: FontWeight.w700,
                color: p.ink,
                height: 1.35,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ─── Input bar ─────────────────────────────────────────────────────────────
class _InputBar extends StatefulWidget {
  const _InputBar({
    this.limitBanner,
    required this.p,
    required this.controller,
    required this.focusNode,
    required this.canSend,
    required this.isSending,
    required this.onSend,
  });
  final Widget? limitBanner;
  final ChatPalette p;
  final TextEditingController controller;
  final FocusNode focusNode;
  final bool canSend;
  final bool isSending;
  final VoidCallback onSend;

  @override
  State<_InputBar> createState() => _InputBarState();
}

class _InputBarState extends State<_InputBar> {
  @override
  void initState() {
    super.initState();
    widget.focusNode.addListener(_onFocus);
  }

  @override
  void dispose() {
    widget.focusNode.removeListener(_onFocus);
    super.dispose();
  }

  void _onFocus() => setState(() {});

  @override
  Widget build(BuildContext context) {
    final p = widget.p;
    final focused = widget.focusNode.hasFocus;
    final length = widget.controller.text.length;

    return Container(
      padding: const EdgeInsets.fromLTRB(14, 12, 14, 14),
      decoration: BoxDecoration(
        color: p.bg,
        border: Border(top: BorderSide(color: p.borderSoft)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (widget.limitBanner != null) ...[
            widget.limitBanner!,
            const SizedBox(height: 10),
          ],
          AnimatedContainer(
            duration: const Duration(milliseconds: 180),
            decoration: BoxDecoration(
              color: p.surface,
              borderRadius: BorderRadius.circular(18),
              border: Border.all(
                color: focused ? p.accent : p.border,
                width: 1.5,
              ),
              boxShadow: focused
                  ? [
                      BoxShadow(
                        color: p.accent.withValues(alpha: 0.10),
                        blurRadius: 0,
                        spreadRadius: 4,
                      ),
                    ]
                  : const [],
            ),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 16,
                      vertical: 4,
                    ),
                    child: TextField(
                      controller: widget.controller,
                      focusNode: widget.focusNode,
                      maxLines: 5,
                      minLines: 1,
                      maxLength: 250,
                      textInputAction: TextInputAction.send,
                      onSubmitted: (_) {
                        if (widget.canSend) widget.onSend();
                      },
                      style: TextStyle(
                        fontFamily: 'Manrope',
                        fontSize: 14,
                        fontWeight: FontWeight.w500,
                        color: p.ink,
                        height: 1.4,
                      ),
                      cursorColor: p.accent,
                      decoration: InputDecoration(
                        isCollapsed: true,
                        contentPadding: const EdgeInsets.symmetric(
                          vertical: 12,
                        ),
                        border: InputBorder.none,
                        hintText: 'Опишите что ищете...',
                        hintStyle: TextStyle(
                          fontFamily: 'Manrope',
                          fontSize: 14,
                          fontWeight: FontWeight.w500,
                          color: p.inkMute,
                        ),
                        counterText: '',
                      ),
                    ),
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.all(6),
                  child: _SendButton(
                    p: p,
                    enabled: widget.canSend,
                    loading: widget.isSending,
                    onTap: widget.onSend,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: 8),
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 4),
            child: Row(
              children: [
                Icon(Icons.auto_awesome, size: 11, color: p.accent2),
                const SizedBox(width: 5),
                Text(
                  'AI подберёт фильтры',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 10.5,
                    fontWeight: FontWeight.w600,
                    color: p.accent2,
                  ),
                ),
                const Spacer(),
                Text(
                  '$length / 250',
                  style: TextStyle(
                    fontFamily: 'Manrope',
                    fontSize: 10.5,
                    fontWeight: FontWeight.w600,
                    color: length > 220 ? p.gold : p.inkMute,
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _SendButton extends StatelessWidget {
  const _SendButton({
    required this.p,
    required this.enabled,
    required this.loading,
    required this.onTap,
  });
  final ChatPalette p;
  final bool enabled;
  final bool loading;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return AnimatedContainer(
      duration: const Duration(milliseconds: 180),
      width: 38,
      height: 38,
      decoration: BoxDecoration(
        gradient: enabled
            ? LinearGradient(
                begin: Alignment.topLeft,
                end: Alignment.bottomRight,
                colors: [p.accent, p.accent2],
              )
            : null,
        color: enabled ? null : p.surface2,
        borderRadius: BorderRadius.circular(13),
        boxShadow: enabled
            ? [
                BoxShadow(
                  color: p.accent.withValues(alpha: 0.45),
                  blurRadius: 12,
                  offset: const Offset(0, 4),
                ),
              ]
            : null,
      ),
      child: Material(
        color: Colors.transparent,
        child: InkWell(
          borderRadius: BorderRadius.circular(13),
          onTap: enabled ? onTap : null,
          child: Center(
            child: loading
                ? const SizedBox(
                    width: 16,
                    height: 16,
                    child: CircularProgressIndicator(
                      color: Colors.white,
                      strokeWidth: 2.2,
                    ),
                  )
                : Icon(
                    Icons.send_rounded,
                    size: 16,
                    color: enabled ? Colors.white : p.inkMute,
                  ),
          ),
        ),
      ),
    );
  }
}
