using System.Text;

namespace FirmaRadar.Helpers
{
    /// <summary>
    /// Hazır sektörlerin açık veri (Overture) karşılığı. Satır: Sektör | kategoriler | firma adında aranan kelimeler (kelime başı).
    /// Kategori alt dallarıyla birlikte aranır. Kelimenin sonundaki "." tam kelime demektir. Kategori ya da kelimeden biri tutarsa firma gelir.
    /// </summary>
    public static class AcikVeriSektor
    {
        private const string Tablo = """
            Restoran|restaurant|restoran restaurant lokanta
            Kafe|cafe coffee_shop tea_room|kafe cafe kahve
            Fast Food|fast_food_restaurant burger_restaurant pizza_restaurant doner_kebab_restaurant sandwich_shop|burger pizza doner. dürüm
            Pastane / Fırın|bakery patisserie_cake_shop cupcake_shop|pastane fırın. fırını unlu.mamul börek
            Dondurmacı|ice_cream_shop frozen_yogurt_shop gelato_shop|dondurma
            Catering / Toplu Yemek|caterer|catering toplu.yemek tabldot
            Gıda Üreticisi|b2b_food_products|gıda.san gıda.üretim
            Gıda Toptancısı|food_beverage_distributor wholesale_grocer meat_wholesaler restaurant_wholesale|gıda.toptan gıda.dağıtım gıda.paz
            Market / Bakkal|grocery_store convenience_store superstore|market. market. bakkal süpermarket
            Kasap / Şarküteri|butcher_shop delicatessen cheese_shop|kasap kasabı şarküteri
            Manav|produce_store farmers_market|manav
            Balıkçı|fishmonger seafood_market|balıkçı balık.pazar
            Kuruyemişçi||kuruyemiş
            İçecek Toptancısı|bottled_water_company beer_wine_spirits_store|içecek meşrubat su.bayi
            Kuaför|hair_salon|kuaför coiffeur hair.
            Berber|barber|berber barber erkek.kuaför
            Güzellik Merkezi / Estetik Merkezi|beauty_salon medical_spa|güzellik estetik beauty
            Cilt Bakımı / Lazer Epilasyon|hair_removal skin_care_and_makeup|epilasyon cilt.bakım lazer.epil
            Spa / Masaj Salonu|spa massage_therapy|spa. masaj
            Nail Art / Manikür Pedikür|nail_salon foot_care|nail manikür tırnak
            Kaş Kirpik Merkezi||kirpik kaş. microblading
            Makyaj / Gelin Makyajı Stüdyosu|makeup_artist|makyaj makeup
            Parfümeri / Kozmetik Mağazası|beauty_supply_store beauty_product_supplier|parfüm kozmetik
            Medikal Estetik Kliniği|plastic_and_reconstructive_surgery medical_spa|medikal.estetik estetik.klinik plastik.cerrah
            Saç Ekim Merkezi|hair_replacement|saç.ekim hair.transplant
            Dövme / Piercing Stüdyosu|tattoo_and_piercing|tattoo dövme piercing
            Hamam / Sauna|public_bath_house|hamam sauna
            Zayıflama Merkezi|weight_loss_center|zayıflama incelme
            Diş Kliniği|dental_clinic|dental dent. ağız.ve.diş diş.hek diş.klin diş.pol diş.merk
            Özel Klinik / Tıp Merkezi|outpatient_care_facility surgery_center|tıp.merkez klinik clinic
            Özel Hastane / Poliklinik|hospital primary_care_or_general_clinic|hastane poliklinik hospital
            Aile Sağlığı Merkezi|family_practice public_health_clinic community_health_center|aile.sağlığı asm. aile.hekim
            Fizyoterapi / Rehabilitasyon Merkezi|physical_medicine_and_rehabilitation|fizyoterapi fizik.tedavi rehabilitasyon
            Psikolog / Psikiyatri Kliniği|behavioral_or_mental_health_clinic|psikolog psikoloji psikiyatri psikoterapi
            Diyetisyen / Beslenme Danışmanı|nutrition_service|diyetisyen beslenme diyet.
            Göz Kliniği|vision_or_eye_care_clinic|göz.merkez göz.hastan göz.klinik
            KBB / Dermatoloji Kliniği|ear_nose_and_throat medical_skin_care|kbb. kulak.burun dermatolo
            Kadın Doğum / Çocuk Sağlığı Kliniği|reproductive_perinatal_and_womens_care pediatric_clinic fertility_clinic|kadın.doğum jinekolo çocuk.sağlığı tüp.bebek
            Ortopedi Kliniği|orthopedics orthopedic_surgery podiatry|ortopedi
            Veteriner|veterinary_care|veteriner
            Eczane|pharmacy_and_drug_store|eczane
            Medikal Firma / Malzeme|medical_supply_store b2b_surgical_appliances_and_supplies prosthetics|medikal
            Optik Mağazası|eyewear_store|optik
            İşitme Cihazı Merkezi|hearing_aid_store audiology|işitme
            Evde Sağlık Hizmeti|home_health_care|evde.sağlık evde.bakım
            Laboratuvar / Görüntüleme Merkezi|laboratory_testing radiology diagnostic_imaging b2b_clinical_lab|laboratuvar laboratuar görüntüleme
            Check Up Merkezi||check.up checkup
            Yaşlı Bakım Merkezi / Huzurevi|senior_living_facility senior_citizen_service|huzurevi huzur.evi yaşlı.bakım
            Oto Servis|automotive_repair auto_restoration_service truck_repair oil_change_station|oto.servis oto.tamir oto.bakım
            Oto Yıkama|car_wash auto_detailing|oto.yıkama oto.kuaför car.wash
            Oto Ekspertiz|car_inspection|ekspertiz
            Galerici / Araç Alım Satım|auto_dealer commercial_vehicle_dealer truck_dealer|oto.galeri otomotiv motors
            Lastikçi / Jant Mağazası|tire_dealer_and_repair tire_shop automotive_wheel_polishing_service|lastik jant
            Oto Elektrikçi|auto_electrical_repair|oto.elektrik
            Kaporta & Boya|auto_body_shop|kaporta oto.boya
            Oto Cam|auto_glass_service|oto.cam cam.filmi
            Yedek Parça / Aksesuar|vehicle_parts_store auto_customization car_stereo_store|yedek.parça oto.aksesuar
            Oto Kurtarma / Çekici Hizmeti|towing_service emergency_roadside_service|oto.kurtar çekici. kurtarma
            Motosiklet Servisi / Galerisi|motorcycle_dealer motorcycle_service|motosiklet moto.
            Araç / Filo Kiralama|vehicle_rental_service auto_leasing|rent.a.car araç.kiralama oto.kiralama filo.
            Egzoz Servisi||egzoz egzos
            Akü Satışı|battery_store|akü. aküsü aküleri
            Oto Klima Servisi||oto.klima
            Rot Balans||rot.balans balans
            Oto Döşeme||oto.döşeme
            Emlak Ofisi|real_estate_agent commercial_real_estate|emlak gayrimenkul remax re/max
            Muhasebe / Mali Müşavirlik|accountant|muhasebe mali.müşavir smmm
            Avukatlık / Hukuk Bürosu|legal_service|avukat hukuk. law.
            Danışmanlık Firması|business_consulting b2b_business_management_service|danışmanlık consulting
            İnsan Kaynakları / İşe Alım Ajansı|employment_agency b2b_human_resource_service career_counseling|insan.kaynak istihdam
            Tercüme Bürosu|translating_and_interpreting_service|tercüme çeviri
            Noter|notary_public|noter. noteri noterliği
            Patent Marka Danışmanı|ip_and_internet_law|patent marka.tescil
            İş Güvenliği Firması / OSGB|occupational_safety occupational_medicine|osgb iş.güvenli iş.sağlığı
            Kalite / Belgelendirme Firması||belgelendirme sertifikasyon certification
            Çağrı Merkezi / Sekreterya|b2b_telemarketing_service b2b_secretarial_service|çağrı.merkez call.center
            Ofis Kiralama / Coworking|coworking_space|coworking sanal.ofis hazır.ofis
            Temizlik Firması|home_cleaning cleaning_service|temizlik
            Güvenlik Firması|security_service|güvenlik.hiz özel.güvenlik
            Haşere İlaçlama|pest_control_service|ilaçlama haşere
            Site / Bina Yönetimi|property_management homeowner_association|site.yönetim bina.yönetim apartman.yönetim tesis.yönetim
            Eğitim / KOBİ Danışmanlığı|b2b_business_management_service|eğitim.danış kobi.
            Dış Ticaret / İhracat Danışmanlığı|import_export_service|dış.ticaret ihracat ithalat
            Marka / Pazarlama / Satış Danışmanlığı|marketing_agency b2b_marketing_consultant|marka.danış pazarlama
            Giyim Mağazası|clothing_store fashion_boutique|giyim butik
            Ayakkabı Mağazası|shoe_store|ayakkabı
            Çanta / Aksesuar Mağazası|luggage_store fashion_accessories_store leather_goods_store|çanta aksesuar
            Saatçi / Kuyumcu|jewelry_store|kuyumcu saatçi mücevher jewelry
            Mobilya Mağazası|furniture_store mattress_store|mobilya furniture
            Beyaz Eşya Mağazası|appliance_store|beyaz.eşya arçelik beko vestel
            Züccaciye / Ev Tekstili|linen_store home_goods_store kitchen_and_bath_store|züccaciye ev.tekstil çeyiz
            Perde / Halı Mağazası|carpet_store|perde halı.
            Aydınlatma Mağazası|lighting_store|aydınlatma avize
            Bebek Ürünleri Mağazası|baby_gear_and_nursery_store childrens_clothing_store|bebek.mağaza bebek.giyim bebek.ürün bebe. baby.store
            Çiçekçi|florist|çiçekçi çiçekevi çiçek.evi çiçek.dünya çiçek.sipariş floris
            Hediyelik Eşya|gift_shop souvenir_store|hediyelik hediye
            Telefon Mağazası|mobile_phone_store|telefon gsm iletişim. turkcell vodafone
            Bilgisayar / Elektronik Mağazası|electronics_store computer_store|bilgisayar elektronik
            Outlet / AVM Mağazası|outlet_store shopping_mall department_store|outlet avm.
            Toptan Giyim / Ayakkabı / Hediyelik|wholesaler clothing_company|toptan
            İnşaat Firması / Müteahhit|contractor home_developer builder|inşaat müteahhit yapı.san yapı.endüstri
            Mimarlık Ofisi|architectural_designer architect|mimarlık mimar. architect
            İç Mimarlık / Dekorasyon|interior_design home_decor_store|iç.mimar dekorasyon
            İnşaat & Yapı Malzemeleri|building_supply_store home_improvement_store|yapı.malzeme yapı.market
            Hırdavat|hardware_store|hırdavat nalbur
            Beton / Hazır Beton Firması|masonry_concrete|beton
            Mermer / Granit Firması|granite_supplier countertop_installation|mermer granit
            Seramik / Parke Mağazası|flooring_contractor|seramik parke
            Kapı Pencere (PVC/Alüminyum Doğrama)|windows_installation door_sales_service garage_door_service|pvc. pimapen pencere kapı. doğrama
            Cam Balkon Firması|patio_covers|cam.balkon
            Tadilat / Boya Badana Firması|painting kitchen_remodeling handyman|tadilat badana boya.
            Sıhhi Tesisatçı|plumbing|tesisat sıhhi
            Elektrik Tesisatçısı|electrician|elektrik.tesisat elektrikçi
            Asansör Firması|elevator_service|asansör
            İzolasyon / Çatı / Mantolama Firması|ceiling_and_roofing_repair_and_service|izolasyon yalıtım mantolama çatı.
            Prefabrik Yapı||prefabrik konteyner çelik.yapı
            Gayrimenkul Geliştirme|home_developer real_estate_investment|gayrimenkul.geliş gayrimenkul.yat gyo.
            Vinç / İş Makinesi Kiralama|machine_and_tool_rental|vinç iş.makin
            Zemin Etüdü / Harita Mühendisliği|land_surveying well_drilling|zemin.etüd zemin.müh harita. jeoloji jeofizik geoteknik
            Kentsel Dönüşüm Firması||kentsel.dönüşüm
            Akıllı Ev Sistemleri|automation_service|akıllı.ev smart.home
            Yazılım Firması|software_development|yazılım software
            Web Tasarım Ajansı|web_designer|web.tasarım
            Mobil Uygulama Geliştirici|software_development|mobil.uygulama
            E-Ticaret Firması|e_commerce_service|e-ticaret eticaret
            Dijital Pazarlama / SEO Ajansı|internet_marketing_service marketing_agency|dijital digital seo.
            Sosyal Medya Ajansı|social_media_agency|sosyal.medya social.media
            Grafik Tasarım Ajansı|graphic_designer product_design|grafik
            Bilişim / IT Destek Firması|information_technology_company it_service_and_computer_repair|bilişim bilgi.tekno
            Siber Güvenlik Firması||siber cyber
            Bulut / Hosting / Veri Merkezi|web_hosting_service internet_service_provider|hosting veri.merkez bulut.bilişim cloud
            ERP / CRM Danışmanı|it_consultant|erp. crm. logo.yazılım
            Bilgisayar Servisi / Mağazası|it_service_and_computer_repair computer_store|bilgisayar
            Telefon Tamiri||telefon.tamir telefon.servis cep.telefon
            Güvenlik Kamerası / Alarm Sistemleri|home_security security_systems|kamera alarm güvenlik.sistem
            Yapay Zeka / Otomasyon Danışmanlığı|automation_service|otomasyon yapay.zeka automation
            Okul / Özel Okul|elementary_school high_school private_school middle_school|kolej okulları özel.okul
            Kreş / Anaokulu|preschool child_care_and_day_care|kreş anaokul gündüz.bakım
            Etüt Merkezi / Dershane|tutoring_service|etüt dershane
            Dil Kursu|language_school|dil.kurs yabancı.dil ingilizce
            Sürücü Kursu|driving_school|sürücü
            Mesleki Eğitim Merkezi|vocational_and_technical_school cosmetology_school|mesleki.eğit
            Robotik / Kodlama Kursu|computer_coaching|robotik kodlama
            Müzik / Sanat / Dans Kursu|music_school art_school dance_studio|müzik.kurs sanat.kurs dans.
            Spor / Yüzme Kursu|swimming_pool gymnastics_center|yüzme spor.okul
            Kişisel Gelişim Kursu|life_coach adult_education_center|kişisel.gelişim
            Sınav Hazırlık Kursu (KPSS/YKS/LGS)|test_preparation|kpss. yks. lgs. kurs.merkez
            Online Eğitim Platformu||online.eğit uzaktan.eğit
            Eğitim Danışmanlığı|educational_service|yurtdışı.eğit yurt.dışı.eğit eğitim.danış
            Yurt / Öğrenci Apartı|hostel|öğrenci.yurd yurdu yurtları
            Kütüphane|library|kütüphane
            Kırtasiye|office_supply_store educational_supply_store|kırtasiye
            Çocuk Atölyesi|kids_recreation_and_party indoor_playcenter|çocuk.atöl oyun.evi oyun.park
            Otel|hotel resort|otel. oteli hotel
            Pansiyon / Apart Otel|bed_and_breakfast inn hostel holiday_rental_home|pansiyon apart.
            Tatil Köyü / Bungalov|resort cabin lodge|tatil.köy bungalov
            Kamp / Karavan Alanı|campground rv_park|kamp.alan karavan
            Turizm / Seyahat Acentesi|travel_service travel_company|turizm seyahat travel
            Tur Operatörü|tour_operator|tur. turları tours
            Transfer Hizmeti|airport_shuttle limo_service|transfer
            Rehberlik Hizmeti|sightseeing_tour_agency visitor_center|rehber guide
            Tekne / Yat Turu|boat_tour boat_rental_and_training|tekne yat. yacht
            Organizasyon Firması|event_or_party_service|organizasyon event
            Düğün Salonu / Kır Düğünü Mekanı|wedding_chapel wedding_planning|düğün kır.bahçe davet.
            Etkinlik / Kongre Merkezi|event_venue|kongre etkinlik fuar
            Ses Işık Sistemleri (Etkinlik)|event_technology_service audio_visual_equipment_store|ses.ışık ses.sistem ses.ve.ışık sahne.sistem
            Doğa / Sağlık Turizmi|food_tour|sağlık.turizm doğa.tur
            Spor Salonu / Fitness Merkezi|gym fitness_trainer|fitness spor.salon gym.
            Pilates / Yoga Stüdyosu|pilates_studio yoga_studio|pilates yoga
            Crossfit / Dövüş Sporları Salonu|martial_arts_club boxing_class boxing_gym boot_camp|crossfit boks. karate. taekwondo muay.thai
            Halı Saha / Tenis Kortu|sport_field sport_court|halı.saha tenis
            Yüzme Havuzu|swimming_pool|havuz
            Dans Stüdyosu|dance_studio|dans. dance bale.
            Bisiklet / Spor Malzemeleri Mağazası|sporting_goods_store|bisiklet spor.malzeme
            Outdoor / Kamp Malzemeleri|outdoor_store hunting_and_fishing_store|outdoor kamp.malzeme av.malzeme
            Pet Shop|animal_and_pet_store|pet.shop petshop
            Evcil Hayvan Kuaförü|pet_care_service|pet.kuaför
            Hobi / Oyuncak Mağazası|toys_and_games_store hobby_shop|oyuncak hobi
            Kitabevi|bookstore|kitabevi kitap sahaf
            Müzik Aleti Mağazası|musical_instrument_and_pro_audio_store|müzik.alet müzik.market
            Fabrika / Üretim Atölyesi|manufacturer industrial_company|fabrika imalat üretim
            CNC Atölyesi / Metal İşleme|machine_shop metal_fabricator welder laser_cutting_service|cnc. metal torna
            Makine İmalatı|machinery_and_tool_manufacturer|makina makine
            Plastik Üreticisi|plastic_manufacturer plastics_company rubber_and_plastics_manufacturer|plastik
            Kalıp İmalatı||kalıp
            Tekstil / Konfeksiyon Atölyesi|textile_manufacturer apparel_manufacturer mill|tekstil konfeksiyon
            Mobilya / Ahşap Atölyesi|furniture_manufacturer carpenter|ahşap mobilya.imalat
            Ambalaj / Etiket Üreticisi|packaging_contractors_and_service packing_supply_store|ambalaj etiket
            Kimya Fabrikası|chemical_plant|kimya
            Boya / Kozmetik / Temizlik Ürünleri Üreticisi|cleaning_products_supplier|boya.san kozmetik.san deterjan
            Elektronik / Kablo Üreticisi|electronic_equipment_supplier electronic_parts_supplier|kablo elektronik.san
            Cam / Seramik Üreticisi|glass_manufacturer|cam.san seramik.san
            Kağıt Üreticisi||kağıt. kağıtçı
            Deri / Ayakkabı / Çanta Üreticisi|bags_luggage_company|deri. ayakkabı.imal
            İş Elbiseleri Üreticisi|uniform_store|iş.elbise iş.kıyafet
            Endüstriyel Mutfak / Soğutma Üreticisi|commercial_refrigeration restaurant_equipment_and_supply|endüstriyel.mutfak soğutma
            Lojistik / Nakliye Firması|freight_and_cargo_service|lojistik nakliye logistics
            Evden Eve Nakliyat|mover|evden.eve nakliyat
            Uluslararası Nakliye|freight_forwarding_agency|uluslararası.nak
            Kargo Şubesi|shipping_center|kargo
            Kurye / Moto Kurye|food_delivery_service|kurye
            Depolama / Soğuk Hava Deposu|storage_facility b2b_storage|depolama soğuk.hava depoculuk
            Gümrük Müşavirliği|customs_broker|gümrük
            Deniz / Hava / Kara Taşımacılığı|ferry_boat_company railroad_freight airline|taşımacılık denizcilik
            Ağır Nakliye / Forklift Kiralama|machine_and_tool_rental|ağır.nakliye forklift
            Personel / Okul Servisi||okul.servis personel.taşıma servis.taşıma
            Minibüs İşletmesi||minibüs midibüs
            Banka Şubesi|bank_or_credit_union|bankası banka.
            Döviz Bürosu|currency_exchange money_transfer_service|döviz
            Finans / Yatırım Danışmanı|financial_advising investing|finansal.danış finans.danış yatırım.danış
            Sigorta Acentesi|insurance_agency|sigorta
            Bireysel Emeklilik Danışmanı||emeklilik
            Kredi Danışmanı|installment_loans credit_and_debt_counseling|kredi.danış
            Muhasebe Bürosu|accountant|muhasebe mali.müşavir smmm
            Faktoring / Leasing Firması||faktoring leasing
            Portföy Yönetimi|trusts investing|portföy
            Finans Teknolojisi Firması||fintech ödeme.kuruluş
            POS / Ödeme Hizmetleri|bank_equipment_service|yazarkasa yazar.kasa ödeme.hizmet
            Bağımsız Denetim||bağımsız.denetim
            Fotoğraf Stüdyosu|photography_service|fotoğraf foto. photography
            Video Çekim / Prodüksiyon Şirketi|video_film_production movie_television_studio broadcasting_media_production|prodüksiyon production film.yapım yapım.
            Reklam Ajansı|advertising_agency b2b_advertising_and_marketing_service|reklam
            Grafik Tasarım Stüdyosu|graphic_designer|grafik
            Matbaa / Dijital Baskı|printing_service|matbaa baskı ofset
            Tabela Firması|sign_making|tabela
            Promosyon Ürünleri||promosyon
            PR / Etkinlik Ajansı|public_relations|halkla.ilişki pr.
            Ses Stüdyosu / Müzik Prodüksiyon|music_production recording_and_rehearsal_studio record_label|ses.stüdyo müzik.yapım kayıt.stüdyo
            Cast / Model / Influencer Ajansı||cast. casting model.ajans influencer
            İçerik Ajansı / Metin Yazarlığı|media_agency|içerik.ajans metin.yazar
            Animasyon Stüdyosu|animation_studio|animasyon
            Elektrik Firması|electric_utility_provider electrical_supply_store|elektrik
            Güneş Enerjisi / GES Kurulum|solar_installation|güneş.enerji solar.enerji solar.sistem
            Enerji Danışmanlığı|energy_company b2b_energy_and_utility_service|enerji
            Jeneratör Satış & Servis||jeneratör
            LED Aydınlatma||led.
            Isıtma Soğutma / Klima Servisi|hvac_service hvac_supplier|klima ısıtma soğutma iklimlendirme
            Doğalgaz / Kombi Servisi|water_heater_installation_repair|doğalgaz kombi
            Su Arıtma Firması|b2b_water_treatment_service water_softening_equipment_supplier|su.arıtma arıtma
            Atık Yönetimi / Geri Dönüşüm|recycling_center garbage_collection_service|geri.dönüşüm atık.yön atık.top
            Çevre Danışmanlığı|environmental_or_ecological_service|çevre.danış çevre.müh
            Su Tesisatı|plumbing|su.tesisat tesisat
            Yangın Söndürme Sistemleri|fire_protection_service|yangın
            Havalandırma Sistemleri|hvac_service|havalandırma
            Tarım Firması|agricultural_service b2b_agriculture_service|tarım
            Sera İşletmesi||sera. seracılık
            Çiftlik / Hayvancılık İşletmesi|farm livestock_breeder|çiftlik çiftliği hayvancılık
            Arıcılık||arıcılık arı.ürün
            Tarım Ürünleri Toptancısı|agricultural_cooperative|hububat bakliyat
            Tohum / Gübre / Zirai İlaç Bayii||tohum gübre zirai
            Tarım Makinaları||tarım.makin traktör
            Peyzaj Firması|landscaping|peyzaj
            Fidanlık / Bahçe Malzemeleri|nursery_and_gardening_store|fidancı fidanlı bahçe.malzeme
            Meyve Sebze Hali|farmers_market|sebze meyve
            Yem Fabrikası / Hayvan Yemi||yem. yemleri
            Belediye / Kamu Kurumu|government_office|belediye müdürlüğü
            Dernek / Vakıf|non_governmental_association charity_organization social_club|dernek derneği vakfı vakıf.
            Kooperatif|agricultural_cooperative|kooperatif
            Meslek Odası / Sendika|labor_union|meslek.odası esnaf şoförler ticaret.odası sanayi.odası mühendisleri.odası sendika
            Spor Kulübü|sport_or_recreation_club sport_team|spor.kulüb sk.
            Kültür Merkezi / Sosyal Tesis|cultural_center|kültür.merkez sosyal.tesis
            Gençlik / Toplum Merkezi|community_center youth_organization|gençlik.merkez
            Üniversite / Araştırma Merkezi|college_university research_institute|üniversite araştırma.merkez
            Teknopark||teknopark teknokent
            Depo / Antrepo|warehouse storage_facility|antrepo depo.
            İkinci El / Hurda Alım Satım|second_hand_store|hurda ikinci.el 2.el spot
            Kuru Temizleme / Çamaşırhane|laundry_service|kuru.temizleme çamaşırhane
            Terzi|sewing_and_alterations|terzi
            Anahtarcı|key_and_locksmith|anahtar çilingir
            Saat Tamiri|watch_store|saat.tamir saatçi
            Beyaz Eşya Servisi|appliance_repair_service|beyaz.eşya.servis yetkili.servis
            Elektrikçi (Genel)|electrician|elektrikçi
            Camcı|glass_and_mirror_sales_service|camcı cam.ayna
            Marangoz / Mobilya Tamiri|carpenter furniture_repair furniture_reupholstery|marangoz
            Halı Yıkama|carpet_cleaning|halı.yıkama
            Otopark|parking|otopark
            """;

        /// <summary>Kelimeler, başında ve sonunda boşluk olan sade firma adında aranır: hepsi boşlukla (kelime başı) başlar, tam kelimeler boşlukla biter.</summary>
        public static readonly IReadOnlyDictionary<string, (string[] Kategoriler, string[] Kelimeler)> Hepsi = Tablo
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Split('|'))
            .ToDictionary(x => x[0], x => (x[1].Split(' ', StringSplitOptions.RemoveEmptyEntries), x[2].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Kelime).ToArray()));

        private static string Kelime(string kelime) => " " + Sade(kelime.Replace('.', ' ')) + (kelime.EndsWith('.') ? " " : "");

        /// <summary>Listede olmayan (elle yazılan) sektör, hazır bir sektörle aynı adı taşımıyorsa firma adında aranır.</summary>
        public static (string[] Kategoriler, string[] Kelimeler) Bul(string sektor)
        {
            var sade = Sade(sektor);
            foreach (var (ad, eslesme) in Hepsi)
                if (Sade(ad) == sade || ad.Split('/').Any(x => Sade(x) == sade))
                    return eslesme;
            return ([], sade.Length < 2 ? [] : [" " + sade]);
        }

        /// <summary>Küçük, işaretsiz harfler; noktalama yerine tek boşluk ("Kâğıthane" = "kagithane"). firma-verisi.py'deki sade() ile aynıdır.</summary>
        public static string Sade(string? s)
        {
            var b = new StringBuilder();
            foreach (var c in (Text.Fold(s) ?? "").Normalize(NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c)) b.Append(c);
                else if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark && b.Length > 0 && b[^1] != ' ') b.Append(' ');
            return b.ToString().TrimEnd();
        }
    }
}
