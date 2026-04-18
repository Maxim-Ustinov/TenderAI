import 'package:dio/dio.dart';
import 'package:tender_ai/core/storage/token_storage.dart';

class ApiClient
{
  final TokenStorage tokenStorage = TokenStorage();
  final Dio dio = Dio();

  ApiClient() {
    dio.options.baseUrl = "https://tuesday-snitch-dipper.ngrok-free.dev";
    dio.interceptors.add(InterceptorsWrapper(
      onRequest:(options, handler) async {
        options.headers['ngrok-skip-browser-warning'] = 'true';
        final token = await tokenStorage.getToken();
        if (token != null)
        {
          options.headers['Authorization'] = 'Bearer $token';
        }
        handler.next(options);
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