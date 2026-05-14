import 'package:dio/dio.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:tender_ai/main.dart';
import 'package:go_router/go_router.dart';

class ApiClient
{
  final TokenStorage tokenStorage = TokenStorage();
  final Dio dio = Dio();

  ApiClient() {
  dio.options.baseUrl = "https://cake-from-population-natural.trycloudflare.com/";
  dio.options.connectTimeout = const Duration(seconds: 30);
  dio.options.receiveTimeout = const Duration(seconds: 60);
  dio.options.sendTimeout = const Duration(seconds: 30);

  dio.interceptors.add(InterceptorsWrapper(
    onRequest: (options, handler) async {
      final token = await tokenStorage.getToken();
      if (token != null) {
        options.headers['Authorization'] = 'Bearer $token';
      }
      handler.next(options);
    },
    onError: (e, handler) async {
      if (e.response?.statusCode == 401) {
        await tokenStorage.deleteToken();
        // Редирект на login. Используем globalNavigatorKey
        final ctx = navigatorKey.currentContext;
        if (ctx != null && ctx.mounted) {
          ctx.go('/login');
        }
      }
      handler.next(e);
    },
  ));
}


  Future<Response> post(String path, dynamic data) async {
    return await dio.post(path, data: data);
  }

  Future<Response> get(String path) async {
    return await dio.get(path);
  }

  Future<Response> delete(String path) async {
    return await dio.delete(path);
  }

  Future<Response> put(String path, Map<String, dynamic> data) async {
    return await dio.put(path, data: data);
  }
}