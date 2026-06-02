import 'package:tender_ai/core/models/search_profile.dart';
import 'package:tender_ai/core/services/profile_service.dart';
import 'package:tender_ai/core/theme/app_palette.dart';
import 'package:tender_ai/core/widgets/app_snack_bar.dart';
import 'package:flutter/material.dart';

class ProfileCard extends StatefulWidget {
  final SearchProfile searchProfile;
  final SearchService searchService;
  final bool hasActivePro;
  final VoidCallback? onTap;
  final VoidCallback? onDeleted;
  final ValueChanged<bool>? onNotificationsChanged;
  const ProfileCard({
    super.key,
    required this.searchProfile,
    required this.searchService,
    required this.hasActivePro,
    this.onTap,
    this.onDeleted,
    this.onNotificationsChanged,
  });

  @override
  State<ProfileCard> createState() => _ProfileCardState();
}

class _ProfileCardState extends State<ProfileCard> {
  late bool _notificationsEnabled;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _notificationsEnabled = widget.hasActivePro
        ? widget.searchProfile.notificationsEnabled
        : false;
  }

  @override
  void didUpdateWidget(covariant ProfileCard oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.hasActivePro != widget.hasActivePro ||
        oldWidget.searchProfile.notificationsEnabled !=
            widget.searchProfile.notificationsEnabled) {
      _notificationsEnabled = widget.hasActivePro
          ? widget.searchProfile.notificationsEnabled
          : false;
    }
  }

  String _formatDate(DateTime? dt) {
    if (dt == null) return '';
    final d = dt.day.toString().padLeft(2, '0');
    final m = dt.month.toString().padLeft(2, '0');
    return '$d.$m.${dt.year}';
  }

  Future<void> _toggleNotifications(bool value) async {
    if (_saving) return;
    if (value && !widget.hasActivePro) {
      _showProSnack();
      return;
    }
    setState(() {
      _notificationsEnabled = value;
      _saving = true;
    });
    final updated = await widget.searchService
        .updateProfile(widget.searchProfile.id!, {
          'name': widget.searchProfile.name,
          'parsedParams': widget.searchProfile.parsedParams,
          'notificationsEnabled': value,
        });
    if (!mounted) return;
    if (updated == null) {
      setState(() {
        _notificationsEnabled = !value;
        _saving = false;
      });
      ScaffoldMessenger.of(context).showAppSnackBar(
        const SnackBar(
          content: Text('Не удалось изменить уведомления'),
          duration: Duration(seconds: 2),
        ),
      );
    } else {
      setState(() => _saving = false);
      widget.onNotificationsChanged?.call(value);
    }
  }

  void _showProSnack() {
    ScaffoldMessenger.of(context).showAppSnackBar(
      const SnackBar(
        content: Text('Уведомления доступны только для PRO-статуса.'),
        duration: Duration(seconds: 2),
      ),
    );
  }

  void _confirmDelete() {
    final p = context.pal;
    showDialog(
      context: context,
      barrierColor: Colors.black.withValues(alpha: 0.65),
      builder: (dialogContext) => Dialog(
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
                child: Icon(
                  Icons.delete_outline_rounded,
                  color: p.red,
                  size: 26,
                ),
              ),
              const SizedBox(height: 14),
              Text(
                'Удаление профиля',
                style: TextStyle(
                  fontFamily: 'Manrope',
                  fontSize: 17,
                  fontWeight: FontWeight.w800,
                  color: p.ink,
                ),
              ),
              const SizedBox(height: 6),
              Text(
                'Вы уверены, что хотите удалить профиль поиска?',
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
                      onPressed: () => Navigator.pop(dialogContext),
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
                      onPressed: () async {
                        final ok = await widget.searchService.deleteProfile(
                          widget.searchProfile.id!,
                        );
                        if (!dialogContext.mounted) return;
                        Navigator.pop(dialogContext);
                        if (ok) {
                          widget.onDeleted?.call();
                        } else if (mounted) {
                          ScaffoldMessenger.of(context).showAppSnackBar(
                            const SnackBar(
                              content: Text('Не удалось удалить профиль'),
                              duration: Duration(seconds: 2),
                            ),
                          );
                        }
                      },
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
  }

  @override
  Widget build(BuildContext context) {
    final p = context.pal;
    final profile = widget.searchProfile;
    return Container(
      decoration: BoxDecoration(
        color: p.surface,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: p.border),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Material(
            color: Colors.transparent,
            child: InkWell(
              onTap: widget.onTap,
              borderRadius: const BorderRadius.vertical(
                top: Radius.circular(18),
              ),
              child: Padding(
                padding: const EdgeInsets.fromLTRB(14, 14, 8, 12),
                child: Row(
                  children: [
                    Container(
                      width: 44,
                      height: 44,
                      decoration: BoxDecoration(
                        color: p.accent.withValues(alpha: 0.14),
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(
                          color: p.accent.withValues(alpha: 0.25),
                        ),
                      ),
                      child: Icon(
                        Icons.gps_fixed_rounded,
                        size: 20,
                        color: p.accent2,
                      ),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            profile.name ?? 'Профиль поиска',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                              fontFamily: 'Manrope',
                              fontSize: 15,
                              fontWeight: FontWeight.w700,
                              color: p.ink,
                              height: 1.25,
                            ),
                          ),
                          if (profile.createdAt != null) ...[
                            const SizedBox(height: 3),
                            Row(
                              children: [
                                Icon(
                                  Icons.event_outlined,
                                  size: 11,
                                  color: p.inkMute,
                                ),
                                const SizedBox(width: 4),
                                Text(
                                  'Создан ${_formatDate(profile.createdAt)}',
                                  style: TextStyle(
                                    fontFamily: 'Manrope',
                                    fontSize: 11,
                                    fontWeight: FontWeight.w500,
                                    color: p.inkMute,
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ],
                      ),
                    ),
                    IconButton(
                      icon: Icon(
                        Icons.delete_outline_rounded,
                        size: 20,
                        color: p.red,
                      ),
                      tooltip: 'Удалить профиль',
                      onPressed: _confirmDelete,
                    ),
                  ],
                ),
              ),
            ),
          ),
          Container(height: 1, color: p.borderSoft),
          Padding(
            padding: const EdgeInsets.fromLTRB(14, 8, 8, 8),
            child: Row(
              children: [
                Container(
                  width: 32,
                  height: 32,
                  decoration: BoxDecoration(
                    color: (_notificationsEnabled ? p.green : p.inkMute)
                        .withValues(alpha: 0.14),
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Icon(
                    _notificationsEnabled
                        ? Icons.notifications_active_rounded
                        : Icons.notifications_off_outlined,
                    size: 16,
                    color: _notificationsEnabled ? p.green : p.inkMute,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    widget.hasActivePro ? 'Уведомления' : 'Уведомления · PRO',
                    style: TextStyle(
                      fontFamily: 'Manrope',
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: p.ink,
                    ),
                  ),
                ),
                if (widget.hasActivePro)
                  Switch(
                    value: _notificationsEnabled,
                    onChanged: _saving ? null : _toggleNotifications,
                    activeThumbColor: Colors.white,
                    activeTrackColor: p.accent,
                    inactiveThumbColor: p.inkMute,
                    inactiveTrackColor: p.surface2,
                    trackOutlineColor: WidgetStateProperty.resolveWith(
                      (states) => states.contains(WidgetState.selected)
                          ? p.accent
                          : p.border,
                    ),
                  )
                else
                  IconButton(
                    tooltip: 'PRO-статус',
                    onPressed: _showProSnack,
                    icon: Icon(Icons.lock_rounded, color: p.gold, size: 19),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
