import 'dart:async';

import 'package:flutter/material.dart';

extension AppSnackBars on ScaffoldMessengerState {
  ScaffoldFeatureController<SnackBar, SnackBarClosedReason> showAppSnackBar(
    SnackBar snackBar, {
    Duration? duration,
  }) {
    clearSnackBars();

    final controller = showSnackBar(snackBar);
    final effectiveDuration = duration ?? snackBar.duration;

    Timer? timer;
    if (effectiveDuration > Duration.zero) {
      timer = Timer(effectiveDuration, controller.close);
      controller.closed.whenComplete(() => timer?.cancel());
    }

    return controller;
  }
}
