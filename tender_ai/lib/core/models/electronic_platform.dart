class ElectronicPlatform {
  String? name;
  String? url;

  ElectronicPlatform({this.name, this.url});

  factory ElectronicPlatform.fromJson(Map<String, dynamic> json) {
    return ElectronicPlatform(
      name: json['name'],
      url: json['url'],
    );
  }
}
