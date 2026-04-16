import 'package:tender_ai/core/api/api_client.dart';
import 'package:tender_ai/core/storage/token_storage.dart';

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
  Future<bool> register(String name, String email, String password) async 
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
    return true;
    } 
    catch(e) 
    {
      print(e);
      return false;
    }
  } 
}