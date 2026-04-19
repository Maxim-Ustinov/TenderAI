import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/storage/token_storage.dart';
import 'package:dio/dio.dart';

class AuthService 
{
  final ApiClient apiClient = ApiClient();
  final TokenStorage tokenStorage = TokenStorage();

  Future<String?> login(String email, String password) async
  {
    try 
    {
    final response = await apiClient.post('/api/auth/login', 
    {
      'email': email,
      'password': password
    });
    final user = response.data['user'];
    await tokenStorage.saveName(user['name']);
    await tokenStorage.saveEmail(user['email']);
    return response.data['token'];
  } 
  catch(e) 
  {
    return null;
  }
}
  Future<String?> register(String name, String email, String password) async 
  {
    try 
    {
      await apiClient.post('/api/auth/register', 
    {
        'name': name,
        'email': email,
        'password': password,
    }
    );
    return null;
    } 
    on DioException catch(e) 
    {
      if (e.response?.statusCode == 400)
      {
        final errors = e.response?.data['errors'] as Map<String, dynamic>?;
        if (errors != null && errors.isNotEmpty)
        {
          final firstField = errors.values.first;
          return (firstField as List).first.toString();
        }
        return 'Неверные данные';
      }
      if (e.response?.statusCode == 409)
      {
        return 'Email уже занят';
      }
      return 'Ошибка сети';
    }
    catch(e)
    {
      return 'Ошибка: $e';
    }
  } 
}