class Customer {
  String? organization;
  String? postalAddress;
  String? location;
  String? responsiblePerson;
  String? email;
  String? phoneNumber;
  String? fax;
  String? additionalInformation;
  String? region;
  String? inn;
  String? ogrn;
  String? kpp;

  Customer({
    this.organization,
    this.postalAddress,
    this.location,
    this.responsiblePerson,
    this.email,
    this.phoneNumber,
    this.fax,
    this.additionalInformation,
    this.region,
    this.inn,
    this.ogrn,
    this.kpp,
  });

  factory Customer.fromJson(Map<String, dynamic> json) {
    return Customer(
      organization: json['organization'],
      postalAddress: json['postalAddress'],
      location: json['location'],
      responsiblePerson: json['responsiblePerson'],
      email: json['email'],
      phoneNumber: json['phoneNumber'],
      fax: json['fax'],
      additionalInformation: json['additionalInformation'],
      region: json['region'],
      inn: json['inn'],
      ogrn: json['ogrn'],
      kpp: json['kpp'],
    );
  }
}
