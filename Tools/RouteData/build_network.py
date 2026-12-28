"""
build_network.py - makes the game's road network file (india_network.json) from OpenStreetMap data.

The game is an endless trip across India: the player starts in a big city, runs along a real highway,
and at every big city on the way chooses which road to take next. This script builds that map:

  - CITIES: the big cities where roads meet (the junctions, and the cities a run can start from)
  - ROADS:  the highways between two cities, each with real waypoint towns in driving order

For every road it uses the same steps as build_routes.py (whose functions it reuses):
  1. picks the real towns along the highway (from the cached list of all towns of India),
  2. fills long empty stretches with highway villages,
  3. looks up the state of every town,
  4. finds famous places along the road (temples, forts, palaces, lakes, city areas, rivers crossed...).

The game reads the result offline: Assets/_Game/Resources/Data/india_network.json
A road is stored in one direction (from -> to); the game drives it backwards too, by mirroring the km.

Run it from anywhere:   python build_network.py
Downloads are cached in raw/ (delete a file there to download it again).

Data (c) OpenStreetMap contributors, available under the Open Database License (ODbL).
"""

import json
import math
import time
import urllib.parse
import urllib.request
import os
import sys

# Reuse everything from the route builder (downloading, town picking, landmark picking)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_routes as br  # noqa: E402  (must come after the path change)

# Where the finished file goes
OUTPUT_FILE = os.path.join(br.PROJECT_DIR, "Assets", "_Game", "Resources", "Data", "india_network.json")

# Middle latitude of India, for the flat-map conversion
REF_LAT = 22.0

# ---------------------------------------------------------------------------
# The cities (junctions). id, English name, Hindi name, state, latitude, longitude
# "start": True marks the cities offered on the start screen.
# ---------------------------------------------------------------------------
CITIES = [
    ("delhi", "Delhi", "दिल्ली", "Delhi", 28.614, 77.209, True),
    ("jaipur", "Jaipur", "जयपुर", "Rajasthan", 26.912, 75.787, True),
    ("agra", "Agra", "आगरा", "Uttar Pradesh", 27.177, 78.008, False),
    ("lucknow", "Lucknow", "लखनऊ", "Uttar Pradesh", 26.847, 80.947, True),
    ("jhansi", "Jhansi", "झाँसी", "Uttar Pradesh", 25.448, 78.568, False),
    ("varanasi", "Varanasi", "वाराणसी", "Uttar Pradesh", 25.317, 82.974, False),
    ("ahmedabad", "Ahmedabad", "अहमदाबाद", "Gujarat", 23.023, 72.571, True),
    ("mumbai", "Mumbai", "मुंबई", "Maharashtra", 19.076, 72.878, True),
    ("pune", "Pune", "पुणे", "Maharashtra", 18.520, 73.857, False),
    ("indore", "Indore", "इंदौर", "Madhya Pradesh", 22.719, 75.857, False),
    ("bhopal", "Bhopal", "भोपाल", "Madhya Pradesh", 23.260, 77.413, True),
    ("nagpur", "Nagpur", "नागपुर", "Maharashtra", 21.1497, 79.0806, True),
    ("raipur", "Raipur", "रायपुर", "Chhattisgarh", 21.251, 81.630, True),
    ("hyderabad", "Hyderabad", "हैदराबाद", "Telangana", 17.385, 78.487, True),
    ("bengaluru", "Bengaluru", "बेंगलुरु", "Karnataka", 12.972, 77.594, True),
    ("chennai", "Chennai", "चेन्नई", "Tamil Nadu", 13.083, 80.270, True),
    ("vijayawada", "Vijayawada", "विजयवाड़ा", "Andhra Pradesh", 16.506, 80.648, True),
    ("visakhapatnam", "Visakhapatnam", "विशाखापत्तनम", "Andhra Pradesh", 17.687, 83.218, False),
    ("bhubaneswar", "Bhubaneswar", "भुवनेश्वर", "Odisha", 20.296, 85.825, True),
    ("kolkata", "Kolkata", "कोलकाता", "West Bengal", 22.573, 88.364, True),
    # --- Added so every state of India is on the map (north, east, northeast, west coast, south) ---
    ("chandigarh", "Chandigarh", "चंडीगढ़", "Chandigarh", 30.733, 76.779, True),
    # Haryana's city: on NH44 between Delhi and Chandigarh (so Haryana has a big city of its own on the map)
    ("panipat", "Panipat", "पानीपत", "Haryana", 29.391, 76.970, True),
    ("amritsar", "Amritsar", "अमृतसर", "Punjab", 31.634, 74.872, True),
    ("jammu", "Jammu", "जम्मू", "Jammu and Kashmir", 32.727, 74.857, False),
    ("srinagar", "Srinagar", "श्रीनगर", "Jammu and Kashmir", 34.084, 74.797, True),
    ("leh", "Leh", "लेह", "Ladakh", 34.152, 77.577, True),
    ("manali", "Manali", "मनाली", "Himachal Pradesh", 32.240, 77.189, True),
    ("dehradun", "Dehradun", "देहरादून", "Uttarakhand", 30.317, 78.032, True),
    ("patna", "Patna", "पटना", "Bihar", 25.594, 85.137, True),
    ("ranchi", "Ranchi", "रांची", "Jharkhand", 23.344, 85.310, True),
    ("siliguri", "Siliguri", "सिलीगुड़ी", "West Bengal", 26.727, 88.395, False),
    ("darjeeling", "Darjeeling", "दार्जिलिंग", "West Bengal", 27.041, 88.266, False),
    ("gangtok", "Gangtok", "गंगटोक", "Sikkim", 27.339, 88.607, True),
    ("guwahati", "Guwahati", "गुवाहाटी", "Assam", 26.144, 91.736, True),
    ("shillong", "Shillong", "शिलांग", "Meghalaya", 25.578, 91.893, True),
    ("silchar", "Silchar", "सिलचर", "Assam", 24.833, 92.779, False),
    ("aizawl", "Aizawl", "आइज़ोल", "Mizoram", 23.727, 92.718, True),
    ("agartala", "Agartala", "अगरतला", "Tripura", 23.831, 91.287, True),
    ("imphal", "Imphal", "इंफाल", "Manipur", 24.817, 93.937, True),
    ("kohima", "Kohima", "कोहिमा", "Nagaland", 25.674, 94.110, True),
    ("itanagar", "Itanagar", "ईटानगर", "Arunachal Pradesh", 27.084, 93.605, True),
    ("panaji", "Panaji", "पणजी", "Goa", 15.490, 73.828, True),
    ("mangaluru", "Mangaluru", "मंगलुरु", "Karnataka", 12.914, 74.856, False),
    ("kochi", "Kochi", "कोच्चि", "Kerala", 9.931, 76.267, True),
    ("thiruvananthapuram", "Thiruvananthapuram", "तिरुवनंतपुरम", "Kerala", 8.524, 76.937, False),
    ("madurai", "Madurai", "मदुरै", "Tamil Nadu", 9.925, 78.120, False),
    ("puducherry", "Puducherry", "पुडुचेरी", "Puducherry", 11.934, 79.830, True),
    # --- Famous cities of every state (added 2026-12-28): positions from OpenStreetMap's town list ---
    # Gujarat
    ("vadodara", "Vadodara", "वडोदरा", "Gujarat", 22.297, 73.194, True),
    ("surat", "Surat", "सूरत", "Gujarat", 21.209, 72.832, True),
    ("kevadia", "Ekta Nagar", "एकता नगर", "Gujarat", 21.878, 73.719, True),
    ("rajkot", "Rajkot", "राजकोट", "Gujarat", 22.305, 70.803, True),
    ("dwarka", "Dwarka", "द्वारका", "Gujarat", 22.242, 68.967, True),
    ("somnath", "Somnath", "सोमनाथ", "Gujarat", 20.888, 70.401, True),
    ("bhuj", "Bhuj", "भुज", "Gujarat", 23.247, 69.668, True),
    # Rajasthan
    ("ajmer", "Ajmer", "अजमेर", "Rajasthan", 26.469, 74.639, True),
    ("udaipur", "Udaipur", "उदयपुर", "Rajasthan", 24.579, 73.686, True),
    ("jodhpur", "Jodhpur", "जोधपुर", "Rajasthan", 26.297, 73.035, True),
    ("jaisalmer", "Jaisalmer", "जैसलमेर", "Rajasthan", 26.912, 70.912, True),
    ("bikaner", "Bikaner", "बीकानेर", "Rajasthan", 28.016, 73.317, True),
    ("kota", "Kota", "कोटा", "Rajasthan", 25.174, 75.857, True),
    # Madhya Pradesh
    ("ujjain", "Ujjain", "उज्जैन", "Madhya Pradesh", 23.189, 75.772, True),
    ("gwalior", "Gwalior", "ग्वालियर", "Madhya Pradesh", 26.204, 78.157, True),
    ("khajuraho", "Khajuraho", "खजुराहो", "Madhya Pradesh", 24.852, 79.934, True),
    # Uttar Pradesh
    ("prayagraj", "Prayagraj", "प्रयागराज", "Uttar Pradesh", 25.438, 81.834, True),
    ("mathura", "Mathura", "मथुरा", "Uttar Pradesh", 27.496, 77.686, True),
    ("ayodhya", "Ayodhya", "अयोध्या", "Uttar Pradesh", 26.799, 82.205, True),
    ("bareilly", "Bareilly", "बरेली", "Uttar Pradesh", 28.355, 79.418, False),
    # Uttarakhand
    ("haridwar", "Haridwar", "हरिद्वार", "Uttarakhand", 29.938, 78.145, True),
    ("rishikesh", "Rishikesh", "ऋषिकेश", "Uttarakhand", 30.109, 78.292, True),
    ("nainital", "Nainital", "नैनीताल", "Uttarakhand", 29.391, 79.461, True),
    # Himachal Pradesh, Punjab, Haryana
    ("shimla", "Shimla", "शिमला", "Himachal Pradesh", 31.104, 77.171, True),
    ("mandi", "Mandi", "मंडी", "Himachal Pradesh", 31.708, 76.929, False),
    ("dharamshala", "Dharamshala", "धर्मशाला", "Himachal Pradesh", 32.214, 76.320, True),
    ("pathankot", "Pathankot", "पठानकोट", "Punjab", 32.269, 75.653, False),
    ("kurukshetra", "Kurukshetra", "कुरुक्षेत्र", "Haryana", 29.969, 76.848, True),
    # Jammu and Kashmir, Ladakh
    ("katra", "Katra", "कटरा", "Jammu and Kashmir", 32.992, 74.932, True),
    ("udhampur", "Udhampur", "उधमपुर", "Jammu and Kashmir", 32.922, 75.133, False),
    ("kargil", "Kargil", "कारगिल", "Ladakh", 34.559, 76.126, True),
    # Bihar, Jharkhand, Sikkim
    ("gaya", "Gaya", "गया", "Bihar", 24.796, 85.008, True),
    ("jamshedpur", "Jamshedpur", "जमशेदपुर", "Jharkhand", 22.802, 86.203, True),
    ("namchi", "Namchi", "नाम्ची", "Sikkim", 27.166, 88.365, True),
    # Northeast
    ("nagaon", "Nagaon", "नगाँव", "Assam", 26.348, 92.686, False),
    ("kaziranga", "Kaziranga", "काज़ीरंगा", "Assam", 26.583, 93.396, True),
    ("jorhat", "Jorhat", "जोरहाट", "Assam", 26.758, 94.208, True),
    ("dimapur", "Dimapur", "दीमापुर", "Nagaland", 25.912, 93.722, True),
    ("jowai", "Jowai", "जोवाई", "Meghalaya", 25.443, 92.197, False),
    ("dawki", "Dawki", "डावकी", "Meghalaya", 25.183, 92.020, True),
    # Odisha, Andhra Pradesh, Telangana, Chhattisgarh
    ("puri", "Puri", "पुरी", "Odisha", 19.808, 85.825, True),
    ("konark", "Konark", "कोणार्क", "Odisha", 19.890, 86.097, True),
    ("tirupati", "Tirupati", "तिरुपति", "Andhra Pradesh", 13.632, 79.423, True),
    ("warangal", "Warangal", "वारंगल", "Telangana", 17.982, 79.597, True),
    ("jagdalpur", "Jagdalpur", "जगदलपुर", "Chhattisgarh", 19.087, 82.024, True),
    # Maharashtra
    ("nashik", "Nashik", "नासिक", "Maharashtra", 20.011, 73.790, True),
    ("sambhajinagar", "Chhatrapati Sambhajinagar", "छत्रपती संभाजीनगर", "Maharashtra", 19.877, 75.339, True),
    # Karnataka
    ("mysuru", "Mysuru", "मैसुरु", "Karnataka", 12.305, 76.655, True),
    ("hubballi", "Hubballi", "हुबली", "Karnataka", 15.352, 75.138, False),
    ("hampi", "Hampi", "हम्पी", "Karnataka", 15.335, 76.460, True),
    ("chitradurga", "Chitradurga", "चित्रदुर्ग", "Karnataka", 14.227, 76.401, False),
    # Tamil Nadu and Kerala
    ("ooty", "Ooty", "ऊटी", "Tamil Nadu", 11.410, 76.695, True),
    ("coimbatore", "Coimbatore", "कोयंबतूर", "Tamil Nadu", 11.002, 76.963, True),
    ("rameswaram", "Rameswaram", "रामेश्वरम", "Tamil Nadu", 9.284, 79.313, True),
    ("kanyakumari", "Kanyakumari", "कन्याकुमारी", "Tamil Nadu", 8.079, 77.550, True),
    ("thanjavur", "Thanjavur", "तंजावुर", "Tamil Nadu", 10.786, 79.138, True),
    ("munnar", "Munnar", "मुन्नार", "Kerala", 10.087, 77.060, True),
]

# ---------------------------------------------------------------------------
# The roads: from-city id, to-city id, highway name, approximate real road km,
# and real towns on the highway in driving order (name, latitude, longitude).
# Every city has at least two roads, so a run never hits a dead end.
# ---------------------------------------------------------------------------
ROADS = [
    ("nagpur", "jhansi", "NH44", 600, [
        ("Seoni", 22.085, 79.550), ("Lakhnadon", 22.600, 79.600), ("Narsinghpur", 22.947, 79.194),
        ("Sagar", 23.838, 78.738), ("Lalitpur", 24.690, 78.419)]),
    ("jhansi", "gwalior", "NH44", 100, [
        ("Datia", 25.667, 78.461)]),
    ("gwalior", "agra", "NH44", 120, [
        ("Morena", 26.497, 78.000), ("Dholpur", 26.702, 77.893)]),
    ("agra", "mathura", "NH19", 60, []),
    ("mathura", "delhi", "NH19", 180, [
        ("Palwal", 28.144, 77.326), ("Faridabad", 28.408, 77.317)]),
    ("delhi", "jaipur", "NH48", 280, [
        ("Gurugram", 28.459, 77.027), ("Dharuhera", 28.206, 76.797), ("Behror", 27.889, 76.287),
        ("Shahpura", 27.389, 75.959)]),
    ("jaipur", "agra", "NH21", 240, [
        ("Dausa", 26.893, 76.336), ("Mahwa", 27.046, 76.930), ("Bharatpur", 27.217, 77.490)]),
    ("jaipur", "ajmer", "NH48", 135, [
        ("Kishangarh", 26.590, 74.854)]),
    ("ajmer", "udaipur", "NH48 / NH58", 270, [
        ("Nasirabad", 26.302, 74.735), ("Bhilwara", 25.347, 74.640), ("Chittorgarh", 24.879, 74.629)]),
    ("udaipur", "ahmedabad", "NH48", 260, [
        ("Kherwara", 23.986, 73.587), ("Himmatnagar", 23.598, 72.966)]),
    ("ahmedabad", "vadodara", "NE1 / NH48", 110, [
        ("Nadiad", 22.693, 72.861)]),
    ("vadodara", "surat", "NH48", 150, [
        ("Bharuch", 21.705, 72.998)]),
    ("surat", "mumbai", "NH48", 285, [
        ("Navsari", 20.951, 72.923), ("Valsad", 20.599, 72.934), ("Daman", 20.414, 72.832),
        ("Virar", 19.455, 72.811)]),
    ("ahmedabad", "indore", "NH47", 400, [
        ("Godhra", 22.776, 73.615), ("Dahod", 22.836, 74.256), ("Jhabua", 22.768, 74.594),
        ("Betma", 22.685, 75.616)]),
    ("mumbai", "pune", "Mumbai-Pune Expressway", 150, [
        ("Panvel", 18.989, 73.117), ("Khopoli", 18.786, 73.346), ("Lonavala", 18.754, 73.405),
        ("Talegaon Dabhade", 18.735, 73.676)]),
    ("mumbai", "nashik", "NH160 / NH60", 170, [
        ("Bhiwandi", 19.296, 73.063), ("Igatpuri", 19.695, 73.563)]),
    ("nashik", "indore", "NH52", 420, [
        ("Malegaon", 20.549, 74.534), ("Dhule", 20.902, 74.775), ("Shirpur", 21.348, 74.880),
        ("Sendhwa", 21.685, 75.096), ("Dhamnod", 22.209, 75.470)]),
    ("mumbai", "sambhajinagar", "Samruddhi Mahamarg", 330, [
        ("Bhiwandi", 19.296, 73.063), ("Igatpuri", 19.695, 73.563), ("Sinnar", 19.845, 74.000),
        ("Shirdi", 19.766, 74.477), ("Vaijapur", 19.923, 74.728)]),
    ("sambhajinagar", "nagpur", "Samruddhi Mahamarg", 450, [
        ("Jalna", 19.841, 75.886), ("Mehkar", 20.150, 76.567), ("Karanja", 20.483, 77.483),
        ("Wardha", 20.745, 78.602)]),
    ("pune", "hyderabad", "NH65", 560, [
        ("Indapur", 18.116, 75.028), ("Solapur", 17.659, 75.906), ("Naldurg", 17.816, 76.290),
        ("Umarga", 17.840, 76.620), ("Zahirabad", 17.681, 77.607), ("Sangareddy", 17.624, 78.087)]),
    ("pune", "hubballi", "NH48", 430, [
        ("Satara", 17.680, 74.018), ("Karad", 17.289, 74.182), ("Kolhapur", 16.705, 74.243),
        ("Belagavi", 15.850, 74.498), ("Dharwad", 15.458, 75.008)]),
    ("hubballi", "chitradurga", "NH48", 210, [
        ("Haveri", 14.794, 75.399), ("Davanagere", 14.464, 75.922)]),
    ("chitradurga", "bengaluru", "NH48", 200, [
        ("Tumakuru", 13.341, 77.101)]),
    ("indore", "bhopal", "NH46", 195, [
        ("Dewas", 22.966, 76.051), ("Sonkatch", 22.972, 76.347), ("Ashta", 23.017, 76.722),
        ("Sehore", 23.200, 77.085)]),
    ("bhopal", "jhansi", "NH146", 330, [
        ("Vidisha", 23.525, 77.806), ("Ganj Basoda", 23.852, 77.937), ("Bina", 24.180, 78.198),
        ("Lalitpur", 24.690, 78.419)]),
    ("bhopal", "nagpur", "NH46 / NH47", 355, [
        ("Obedullaganj", 23.000, 77.584), ("Itarsi", 22.614, 77.762), ("Betul", 21.905, 77.898),
        ("Multai", 21.770, 78.255), ("Saoner", 21.385, 78.920)]),
    ("jhansi", "lucknow", "NH27", 300, [
        ("Moth", 25.722, 78.950), ("Orai", 25.990, 79.450), ("Kalpi", 26.117, 79.737),
        ("Kanpur", 26.449, 80.331), ("Unnao", 26.540, 80.488)]),
    ("agra", "lucknow", "Agra-Lucknow Expressway", 335, [
        ("Firozabad", 27.151, 78.396), ("Shikohabad", 27.108, 78.587), ("Kannauj", 27.055, 79.914)]),
    ("delhi", "bareilly", "NH9", 255, [
        ("Ghaziabad", 28.669, 77.454), ("Hapur", 28.730, 77.776), ("Gajraula", 28.846, 78.236),
        ("Moradabad", 28.839, 78.773), ("Rampur", 28.807, 79.026)]),
    ("bareilly", "lucknow", "NH30", 255, [
        ("Shahjahanpur", 27.880, 79.910), ("Sitapur", 27.568, 80.683)]),
    ("lucknow", "varanasi", "NH731", 300, [
        ("Sultanpur", 26.258, 82.072), ("Jaunpur", 25.746, 82.684)]),
    ("varanasi", "kolkata", "NH19", 680, [
        ("Sasaram", 24.951, 84.031), ("Aurangabad", 24.752, 84.374), ("Dhanbad", 23.795, 86.430),
        ("Asansol", 23.685, 86.983), ("Durgapur", 23.520, 87.312), ("Bardhaman", 23.232, 87.863)]),
    ("kolkata", "bhubaneswar", "NH16", 445, [
        ("Howrah", 22.596, 88.264), ("Uluberia", 22.470, 88.110), ("Kharagpur", 22.346, 87.232),
        ("Balasore", 21.494, 86.933), ("Bhadrak", 21.054, 86.516), ("Cuttack", 20.463, 85.883)]),
    ("bhubaneswar", "visakhapatnam", "NH16", 445, [
        ("Khordha", 20.182, 85.617), ("Brahmapur", 19.315, 84.793), ("Ichchapuram", 19.114, 84.687),
        ("Srikakulam", 18.297, 83.897), ("Vizianagaram", 18.117, 83.411)]),
    ("visakhapatnam", "vijayawada", "NH16", 350, [
        ("Anakapalle", 17.691, 83.004), ("Tuni", 17.359, 82.546), ("Rajahmundry", 17.000, 81.804),
        ("Eluru", 16.711, 81.095)]),
    ("vijayawada", "chennai", "NH16", 450, [
        ("Guntur", 16.307, 80.436), ("Ongole", 15.506, 80.049), ("Kavali", 14.913, 79.993),
        ("Nellore", 14.443, 79.987), ("Gudur", 14.150, 79.851)]),
    ("hyderabad", "vijayawada", "NH65", 275, [
        ("Choutuppal", 17.251, 78.896), ("Suryapet", 17.140, 79.623), ("Kodad", 16.998, 79.966),
        ("Nandigama", 16.773, 80.287)]),
    ("nagpur", "hyderabad", "NH44", 500, [
        ("Hinganghat", 20.548, 78.839), ("Pandharkawada", 20.020, 78.530), ("Adilabad", 19.664, 78.532),
        ("Nirmal", 19.096, 78.344), ("Kamareddy", 18.320, 78.341)]),
    ("hyderabad", "bengaluru", "NH44", 570, [
        ("Shadnagar", 17.070, 78.200), ("Jadcherla", 16.763, 78.138), ("Kurnool", 15.828, 78.037),
        ("Dhone", 15.395, 77.871), ("Gooty", 15.113, 77.640), ("Anantapur", 14.682, 77.600),
        ("Penukonda", 14.081, 77.596), ("Bagepalli", 13.783, 77.790), ("Devanahalli", 13.247, 77.712)]),
    ("bengaluru", "chennai", "NH48", 345, [
        ("Hosur", 12.740, 77.825), ("Krishnagiri", 12.519, 78.214), ("Ambur", 12.792, 78.716),
        ("Vellore", 12.916, 79.132), ("Sriperumbudur", 12.967, 79.942)]),
    ("nagpur", "raipur", "NH53", 290, [
        ("Bhandara", 21.167, 79.651), ("Sakoli", 21.080, 79.980), ("Deori", 21.070, 80.370),
        ("Rajnandgaon", 21.097, 81.033), ("Durg", 21.190, 81.284), ("Bhilai", 21.209, 81.429)]),
    ("raipur", "bhubaneswar", "NH53 / NH55", 560, [
        ("Arang", 21.196, 81.970), ("Mahasamund", 21.107, 82.095), ("Saraipali", 21.330, 83.000),
        ("Bargarh", 21.333, 83.619), ("Sambalpur", 21.467, 83.973), ("Angul", 20.840, 85.101),
        ("Dhenkanal", 20.659, 85.596), ("Cuttack", 20.463, 85.883)]),
    ("raipur", "jagdalpur", "NH30", 290, [
        ("Dhamtari", 20.707, 81.549), ("Kanker", 20.272, 81.493), ("Kondagaon", 19.590, 81.664)]),
    ("jagdalpur", "visakhapatnam", "NH26 / NH516E", 290, [
        ("Jeypore", 18.856, 82.571), ("Koraput", 18.812, 82.712), ("Araku Valley", 18.327, 82.875)]),
    # ---------------- Added so every state of India can be reached ----------------
    # North: Haryana, Chandigarh, Punjab, Jammu and Kashmir, Ladakh, Himachal Pradesh, Uttarakhand
    # Delhi -> Chandigarh on NH44, split at Panipat (Haryana's city on the map)
    ("delhi", "panipat", "NH44", 116, [
        ("Sonipat", 28.994, 77.019), ("Samalkha", 29.235, 77.012)]),
    ("panipat", "kurukshetra", "NH44", 75, [
        ("Karnal", 29.686, 76.990)]),
    ("kurukshetra", "chandigarh", "NH44", 90, [
        ("Ambala", 30.378, 76.776), ("Zirakpur", 30.643, 76.817)]),
    ("chandigarh", "amritsar", "NH5 / NH44", 230, [
        ("Kharar", 30.746, 76.645), ("Samrala", 30.837, 76.191), ("Ludhiana", 30.901, 75.857),
        ("Phagwara", 31.224, 75.770), ("Jalandhar", 31.326, 75.576), ("Kartarpur", 31.441, 75.498),
        ("Beas", 31.518, 75.290)]),
    ("amritsar", "pathankot", "NH54", 110, [
        ("Batala", 31.819, 75.204), ("Gurdaspur", 32.041, 75.405)]),
    ("pathankot", "jammu", "NH44", 110, [
        ("Kathua", 32.370, 75.523), ("Samba", 32.562, 75.119)]),
    ("jammu", "udhampur", "NH44", 65, []),
    ("udhampur", "srinagar", "NH44", 205, [
        ("Chenani", 33.031, 75.282), ("Ramban", 33.242, 75.194),
        ("Banihal", 33.437, 75.195), ("Qazigund", 33.592, 75.160), ("Anantnag", 33.731, 75.149),
        ("Awantipora", 33.919, 75.012), ("Pampore", 34.020, 74.931)]),
    ("jammu", "katra", "NH144", 50, []),
    ("katra", "udhampur", "Katra - Udhampur road", 35, []),
    ("srinagar", "kargil", "NH1", 205, [
        ("Ganderbal", 34.226, 74.775), ("Sonamarg", 34.300, 75.293), ("Drass", 34.429, 75.756)]),
    ("kargil", "leh", "NH1", 215, [
        ("Mulbekh", 34.383, 76.366), ("Lamayuru", 34.283, 76.775), ("Nimmoo", 34.197, 77.335)]),
    ("leh", "manali", "Leh-Manali Highway", 430, [
        ("Upshi", 33.830, 77.817), ("Sarchu", 32.900, 77.570), ("Keylong", 32.571, 77.032),
        ("Sissu", 32.481, 77.120)]),
    ("manali", "mandi", "NH3", 110, [
        ("Kullu", 31.958, 77.109)]),
    ("mandi", "chandigarh", "NH205", 200, [
        ("Sundarnagar", 31.533, 76.892), ("Bilaspur", 31.339, 76.760), ("Kiratpur Sahib", 31.180, 76.570),
        ("Rupnagar", 30.966, 76.533)]),
    ("chandigarh", "shimla", "NH5", 115, [
        ("Kalka", 30.838, 76.940), ("Solan", 30.908, 77.102)]),
    ("shimla", "mandi", "NH205 / Shimla - Mandi road", 150, []),
    ("mandi", "dharamshala", "NH154", 150, [
        ("Jogindernagar", 31.987, 76.789), ("Palampur", 32.110, 76.536)]),
    ("dharamshala", "pathankot", "NH154", 90, [
        ("Kangra", 32.103, 76.272), ("Nurpur", 32.300, 75.884)]),
    ("delhi", "haridwar", "NH334", 215, [
        ("Meerut", 28.984, 77.706), ("Muzaffarnagar", 29.473, 77.708), ("Roorkee", 29.854, 77.888)]),
    ("haridwar", "dehradun", "NH7", 55, [
        ("Doiwala", 30.176, 78.124)]),
    ("haridwar", "rishikesh", "NH7", 25, []),
    ("rishikesh", "dehradun", "Rishikesh - Dehradun road", 45, []),
    ("bareilly", "nainital", "NH109", 145, [
        ("Kichha", 28.910, 79.519), ("Haldwani", 29.214, 79.528)]),
    ("nainital", "haridwar", "NH309 / NH74", 260, [
        ("Kaladhungi", 29.285, 79.347), ("Ramnagar", 29.394, 79.126), ("Kashipur", 29.212, 78.962),
        ("Najibabad", 29.613, 78.343)]),
    ("dehradun", "chandigarh", "NH7", 170, [
        ("Paonta Sahib", 30.437, 77.624), ("Nahan", 30.560, 77.296), ("Kala Amb", 30.506, 77.209),
        ("Panchkula", 30.694, 76.861)]),
    # East: Bihar, Jharkhand, north Bengal and Sikkim
    ("varanasi", "patna", "NH19 / NH922", 250, [
        ("Pt. Deen Dayal Upadhyaya Nagar", 25.283, 83.120), ("Buxar", 25.564, 83.978), ("Dumraon", 25.553, 84.150),
        ("Arrah", 25.556, 84.663)]),
    ("patna", "ranchi", "NH20 / NH33", 330, [
        ("Bihar Sharif", 25.198, 85.522), ("Nawada", 24.886, 85.544), ("Koderma", 24.468, 85.594),
        ("Hazaribagh", 23.992, 85.361), ("Ramgarh", 23.630, 85.521)]),
    ("ranchi", "jamshedpur", "NH33", 130, [
        ("Bundu", 23.177, 85.590), ("Chandil", 22.959, 86.051)]),
    ("jamshedpur", "kolkata", "NH18 / NH16", 280, [
        ("Baharagora", 22.271, 86.725), ("Kharagpur", 22.346, 87.232), ("Kolaghat", 22.433, 87.870)]),
    ("patna", "gaya", "NH22", 100, [
        ("Jehanabad", 25.211, 84.987)]),
    ("gaya", "ranchi", "NH19 / NH20", 230, [
        ("Bodh Gaya", 24.695, 84.991), ("Hazaribagh", 23.992, 85.362), ("Ramgarh", 23.630, 85.521)]),
    ("patna", "siliguri", "NH31 / NH27", 560, [
        ("Bakhtiyarpur", 25.461, 85.531), ("Mokama", 25.390, 85.920), ("Begusarai", 25.418, 86.133),
        ("Khagaria", 25.502, 86.479), ("Naugachia", 25.390, 87.100), ("Purnia", 25.778, 87.475),
        ("Kishanganj", 26.105, 87.950)]),
    ("kolkata", "siliguri", "NH12", 570, [
        ("Ranaghat", 23.180, 88.567), ("Krishnanagar", 23.405, 88.490), ("Baharampur", 24.100, 88.252),
        ("Farakka", 24.813, 87.900), ("English Bazar", 25.003, 88.143), ("Raiganj", 25.618, 88.122),
        ("Islampur", 26.267, 88.192)]),
    ("siliguri", "gangtok", "NH10", 115, [
        ("Sevoke", 26.888, 88.475), ("Rangpo", 27.177, 88.531), ("Singtam", 27.234, 88.495),
        ("Ranipool", 27.292, 88.590)]),
    ("gangtok", "namchi", "NH10 / Namchi road", 80, [
        ("Singtam", 27.234, 88.495)]),
    ("namchi", "darjeeling", "Jorethang road", 60, [
        ("Jorethang", 27.107, 88.323)]),
    ("darjeeling", "siliguri", "Hill Cart Road", 65, [
        ("Ghum", 27.009, 88.252), ("Sonada", 26.962, 88.276), ("Kurseong", 26.881, 88.278)]),
    # Northeast: Assam, Meghalaya, Mizoram, Tripura, Manipur, Nagaland, Arunachal Pradesh
    ("siliguri", "guwahati", "NH27", 470, [
        ("Dhupguri", 26.590, 89.010), ("Falakata", 26.523, 89.209), ("Bongaigaon", 26.477, 90.558),
        ("Bijni", 26.496, 90.704), ("Nalbari", 26.444, 91.440)]),
    ("guwahati", "shillong", "NH6", 100, [
        ("Jorabat", 26.106, 91.876), ("Nongpoh", 25.903, 91.876), ("Umiam", 25.660, 91.900)]),
    ("shillong", "jowai", "NH6", 65, []),
    ("jowai", "silchar", "NH6", 150, [
        ("Khliehriat", 25.358, 92.371), ("Badarpur", 24.868, 92.597)]),
    ("shillong", "dawki", "NH206", 85, [
        ("Pynursla", 25.309, 91.901)]),
    ("dawki", "jowai", "Dawki - Jowai road", 60, []),
    ("silchar", "aizawl", "NH306", 180, [
        ("Vairengte", 24.497, 92.761), ("Kolasib", 24.224, 92.678), ("Sairang", 23.810, 92.650)]),
    ("aizawl", "agartala", "NH108 / NH8", 400, [
        ("Mamit", 23.930, 92.484), ("Kanchanpur", 24.200, 92.030), ("Kumarghat", 24.162, 91.832),
        ("Ambassa", 23.927, 91.857), ("Teliamura", 23.840, 91.623)]),
    ("silchar", "agartala", "NH8", 270, [
        ("Karimganj", 24.869, 92.355), ("Dharmanagar", 24.374, 92.168), ("Kumarghat", 24.162, 91.832),
        ("Ambassa", 23.927, 91.857), ("Teliamura", 23.840, 91.623)]),
    ("silchar", "imphal", "NH37", 260, [
        ("Jiribam", 24.806, 93.111), ("Nungba", 24.765, 93.432), ("Noney", 24.850, 93.620)]),
    ("imphal", "kohima", "NH2", 140, [
        ("Kangpokpi", 25.137, 93.968), ("Senapati", 25.267, 94.021), ("Mao", 25.513, 94.130)]),
    ("guwahati", "nagaon", "NH27", 125, [
        ("Jagiroad", 26.117, 92.200)]),
    ("nagaon", "dimapur", "NH27 / NH29", 160, [
        ("Bokajan", 26.020, 93.770)]),
    ("dimapur", "kohima", "NH29", 70, [
        ("Chumoukedima", 25.800, 93.780)]),
    ("nagaon", "kaziranga", "NH715", 95, [
        ("Kaliabor", 26.550, 92.980)]),
    ("kaziranga", "jorhat", "NH715", 95, [
        ("Bokakhat", 26.641, 93.601)]),
    ("guwahati", "itanagar", "NH15", 370, [
        ("Mangaldoi", 26.443, 92.031), ("Tezpur", 26.633, 92.800), ("Biswanath Chariali", 26.727, 93.150),
        ("Gohpur", 26.881, 93.617), ("Naharlagun", 27.105, 93.695)]),
    ("itanagar", "jorhat", "NH15 / NH715", 420, [
        ("North Lakhimpur", 27.236, 94.106), ("Dhemaji", 27.482, 94.582), ("Dibrugarh", 27.480, 94.910),
        ("Sivasagar", 26.985, 94.637)]),
    ("jorhat", "dimapur", "NH129", 160, [
        ("Golaghat", 26.511, 93.974)]),
    # West coast and the far south: Goa, coastal Karnataka, Kerala, south Tamil Nadu, Puducherry
    ("mumbai", "panaji", "NH66", 590, [
        ("Panvel", 18.989, 73.117), ("Pen", 18.737, 73.096), ("Mahad", 18.083, 73.420),
        ("Chiplun", 17.533, 73.516), ("Lanja", 16.860, 73.550), ("Kankavli", 16.268, 73.709),
        ("Kudal", 16.010, 73.690), ("Sawantwadi", 15.905, 73.821), ("Mapusa", 15.591, 73.809)]),
    ("panaji", "mangaluru", "NH66", 360, [
        ("Margao", 15.278, 73.958), ("Karwar", 14.814, 74.129), ("Ankola", 14.660, 74.300),
        ("Kumta", 14.426, 74.418), ("Honnavar", 14.283, 74.444), ("Bhatkal", 13.986, 74.556),
        ("Kundapura", 13.626, 74.690), ("Udupi", 13.341, 74.747)]),
    ("mangaluru", "mysuru", "NH275", 250, [
        ("Puttur", 12.760, 75.201), ("Sullia", 12.558, 75.389), ("Madikeri", 12.420, 75.739),
        ("Kushalnagar", 12.457, 75.959), ("Hunsur", 12.310, 76.290)]),
    ("mysuru", "bengaluru", "NH275", 145, [
        ("Srirangapatna", 12.414, 76.704), ("Mandya", 12.522, 76.897), ("Ramanagara", 12.722, 77.281)]),
    ("hubballi", "hampi", "NH67", 165, [
        ("Gadag", 15.430, 75.629), ("Koppal", 15.350, 76.155), ("Hosapete", 15.266, 76.387)]),
    ("hampi", "chitradurga", "NH50", 145, [
        ("Hosapete", 15.266, 76.387)]),
    ("mysuru", "ooty", "NH766 / NH181", 125, [
        ("Gundlupet", 11.808, 76.692)]),
    ("ooty", "coimbatore", "NH181", 85, [
        ("Coonoor", 11.353, 76.795), ("Mettupalayam", 11.306, 76.936)]),
    ("coimbatore", "kochi", "NH544", 190, [
        ("Palakkad", 10.768, 76.652), ("Thrissur", 10.526, 76.215)]),
    ("coimbatore", "madurai", "NH83", 215, [
        ("Palani", 10.451, 77.515), ("Dindigul", 10.366, 77.969)]),
    ("kochi", "munnar", "NH85", 130, [
        ("Kothamangalam", 10.064, 76.622), ("Adimali", 10.014, 76.955)]),
    ("munnar", "madurai", "NH85", 160, [
        ("Bodinayakanur", 10.011, 77.349), ("Theni", 10.011, 77.481)]),
    ("mangaluru", "kochi", "NH66", 420, [
        ("Kasaragod", 12.500, 74.990), ("Kanhangad", 12.310, 75.090), ("Payyanur", 12.100, 75.200),
        ("Kannur", 11.874, 75.370), ("Thalassery", 11.749, 75.488), ("Vadakara", 11.600, 75.590),
        ("Kozhikode", 11.258, 75.780), ("Kuttippuram", 10.840, 76.030), ("Guruvayur", 10.594, 76.039),
        ("Kodungallur", 10.233, 76.198)]),
    ("kochi", "thiruvananthapuram", "NH66", 210, [
        ("Cherthala", 9.684, 76.336), ("Alappuzha", 9.498, 76.339), ("Kayamkulam", 9.172, 76.501),
        ("Kollam", 8.893, 76.614), ("Attingal", 8.696, 76.815)]),
    ("thiruvananthapuram", "kanyakumari", "NH66", 90, [
        ("Neyyattinkara", 8.400, 77.087), ("Marthandam", 8.307, 77.222), ("Nagercoil", 8.177, 77.434)]),
    ("kanyakumari", "madurai", "NH44", 245, [
        ("Tirunelveli", 8.713, 77.756), ("Kovilpatti", 9.172, 77.869), ("Virudhunagar", 9.585, 77.958)]),
    ("madurai", "rameswaram", "NH87", 175, [
        ("Ramanathapuram", 9.365, 78.834)]),
    ("rameswaram", "kanyakumari", "East Coast Road", 310, [
        ("Ramanathapuram", 9.365, 78.834), ("Thoothukudi", 8.805, 78.145), ("Tiruchendur", 8.496, 78.123)]),
    ("madurai", "thanjavur", "NH38 / NH36", 190, [
        ("Melur", 10.030, 78.340), ("Tiruchirappalli", 10.805, 78.686)]),
    ("thanjavur", "puducherry", "NH36", 170, [
        ("Kumbakonam", 10.960, 79.385), ("Chidambaram", 11.399, 79.693), ("Cuddalore", 11.748, 79.768)]),
    ("chennai", "puducherry", "East Coast Road", 155, [
        ("Mamallapuram", 12.627, 80.192), ("Kalpakkam", 12.520, 80.160), ("Marakkanam", 12.190, 79.950)]),
    # ---------------- Famous cities of every state (added 2026-12-28) ----------------
    # Gujarat: Statue of Unity, Saurashtra (Rajkot, Dwarka, Somnath) and Kutch
    ("vadodara", "kevadia", "SH11 / Statue of Unity road", 90, [
        ("Dabhoi", 22.134, 73.420)]),
    ("kevadia", "surat", "SH160 / NH48", 155, [
        ("Rajpipla", 21.870, 73.505), ("Ankleshwar", 21.629, 72.995)]),
    ("ahmedabad", "rajkot", "NH47", 215, [
        ("Limbdi", 22.567, 71.806)]),
    ("rajkot", "dwarka", "NH51", 225, [
        ("Jamnagar", 22.473, 70.055), ("Khambhalia", 22.205, 69.652)]),
    ("dwarka", "somnath", "NH51 coastal highway", 235, [
        ("Porbandar", 21.641, 69.611), ("Mangrol", 21.124, 70.120)]),
    ("somnath", "rajkot", "NH51 / NH27", 195, [
        ("Junagadh", 21.522, 70.458), ("Jetpur", 21.754, 70.619), ("Gondal", 21.958, 70.801)]),
    ("rajkot", "bhuj", "NH27 / NH41", 230, [
        ("Morbi", 22.818, 70.835), ("Bhachau", 23.298, 70.346), ("Anjar", 23.110, 70.028)]),
    ("bhuj", "ahmedabad", "NH27 / SH", 370, [
        ("Bhachau", 23.298, 70.346), ("Radhanpur", 23.832, 71.610), ("Patan", 23.851, 72.113),
        ("Mehsana", 23.600, 72.390)]),
    # Rajasthan: the desert cities and Kota
    ("ajmer", "jodhpur", "NH58 / NH25", 200, [
        ("Beawar", 26.099, 74.313), ("Bilara", 26.182, 73.709)]),
    ("jodhpur", "jaisalmer", "NH125 / NH11", 285, [
        ("Pokaran", 26.920, 71.920)]),
    ("jaisalmer", "bikaner", "NH11", 330, [
        ("Kolayat", 27.835, 72.959)]),
    ("bikaner", "jaipur", "NH11 / NH52", 335, [
        ("Sri Dungargarh", 28.093, 74.011), ("Ratangarh", 28.075, 74.624), ("Sikar", 27.609, 75.140),
        ("Ringas", 27.366, 75.568)]),
    ("jodhpur", "udaipur", "NH62 / Kumbhalgarh road", 250, [
        ("Pali", 25.768, 73.328), ("Desuri", 25.279, 73.569), ("Gogunda", 24.758, 73.529)]),
    ("jaipur", "kota", "NH52", 245, [
        ("Tonk", 26.161, 75.786), ("Bundi", 25.442, 75.638)]),
    # Madhya Pradesh and Uttar Pradesh: Ujjain, Khajuraho, Prayagraj, Ayodhya
    ("kota", "ujjain", "NH52 / SH", 290, [
        ("Jhalawar", 24.593, 76.166), ("Agar", 23.715, 76.008)]),
    ("ujjain", "indore", "SH27", 55, []),
    ("jhansi", "khajuraho", "NH39", 175, [
        ("Chhatarpur", 24.920, 79.584)]),
    ("khajuraho", "prayagraj", "NH39 / NH30", 330, [
        ("Panna", 24.720, 80.186), ("Satna", 24.575, 80.833), ("Rewa", 24.536, 81.293)]),
    ("lucknow", "prayagraj", "NH30", 200, [
        ("Raebareli", 26.221, 81.247)]),
    ("prayagraj", "varanasi", "NH19", 120, []),
    ("lucknow", "ayodhya", "NH27", 135, [
        ("Barabanki", 26.927, 81.195)]),
    ("ayodhya", "prayagraj", "NH330", 170, [
        ("Sultanpur", 26.259, 82.072), ("Pratapgarh", 25.921, 82.002)]),
    # Odisha: the golden triangle of Bhubaneswar, Puri and Konark
    ("bhubaneswar", "puri", "NH316", 62, [
        ("Pipili", 20.120, 85.837)]),
    ("puri", "konark", "Marine Drive", 35, []),
    ("konark", "bhubaneswar", "Konark - Bhubaneswar road", 65, []),
    # Andhra Pradesh and Telangana: Tirupati and Warangal
    ("chennai", "tirupati", "NH716", 140, [
        ("Tiruttani", 13.177, 79.613), ("Puttur", 13.438, 79.552)]),
    ("tirupati", "bengaluru", "NH69 / NH75", 250, [
        ("Chittoor", 13.216, 79.097), ("Palamaner", 13.199, 78.747), ("Kolar", 13.137, 78.134)]),
    ("hyderabad", "warangal", "NH163", 145, [
        ("Bhongir", 17.517, 78.886), ("Jangaon", 17.724, 79.157)]),
    ("warangal", "vijayawada", "NH563 / NH65", 240, [
        ("Khammam", 17.247, 80.150)]),
]

# ---------------------------------------------------------------------------
# One combined "near the road" download per road (villages + places of worship + city areas).
# build_routes.py asks for these separately; one query per road halves the number of downloads.
# ---------------------------------------------------------------------------

# Answers already downloaded in this run, by road id
_near_cache = {}


def download_near(route_id, line_latlon):
    """Villages, named places of worship and named city areas close to one road line (one query)."""
    if route_id in _near_cache:
        return _near_cache[route_id]
    coords = ",".join(f"{lat:.4f},{lon:.4f}" for lat, lon in line_latlon)
    village_m = int(br.VILLAGE_DISTANCE_KM * 1000)
    worship_m = int(br.NEARBY_WORSHIP_KM * 1000)
    area_m = int(br.NEARBY_AREA_KM * 1000)
    query = f"""
    [out:json][timeout:300]{br.bbox_setting(line_latlon, br.NEARBY_AREA_KM)};
    (
      node["place"="village"](around:{village_m},{coords});
      nwr["amenity"="place_of_worship"]["name"](around:{worship_m},{coords});
      node["place"~"^(suburb|quarter|neighbourhood)$"]["name"](around:{area_m},{coords});
    );
    out center tags;
    """
    elements = br.overpass(query, f"near_{route_id}.json")["elements"]
    # "out center" gives ways/relations a centre instead of lat/lon: copy it so all elements look alike
    for element in elements:
        if "lat" not in element and "center" in element:
            element["lat"], element["lon"] = element["center"]["lat"], element["center"]["lon"]
    _near_cache[route_id] = elements
    return elements


def villages_from_near(route_id, line_latlon):
    """Only the villages of the combined download (replaces build_routes.download_villages)."""
    return [e for e in download_near(route_id, line_latlon) if e.get("tags", {}).get("place") == "village"]


def nearby_from_near(route_id, line_latlon):
    """Only the temples and city areas of the combined download (replaces build_routes.download_nearby_places)."""
    return [e for e in download_near(route_id, line_latlon) if e.get("tags", {}).get("place") != "village"]


# Plug the combined download into the route builder
br.download_villages = villages_from_near
br.download_nearby_places = nearby_from_near


# ---------------------------------------------------------------------------
# Quick mode (python build_network.py --quick)
# The public Overpass servers are often overloaded. In quick mode every download gets ONE try per
# server with a short timeout, and after a fixed time budget no new downloads are started at all.
# A missing answer becomes an empty list (that road simply gets fewer villages / famous places) and
# is NOT cached, so a later normal run fills it in. Cached answers are always used.
# ---------------------------------------------------------------------------

# --offline: use only the downloads already cached (no internet at all); implies quick mode
OFFLINE_MODE = "--offline" in sys.argv

# True when the script was started with --quick (or --offline)
QUICK_MODE = "--quick" in sys.argv or OFFLINE_MODE

# Seconds one quick download may take before we give up on that server
QUICK_TIMEOUT_SECONDS = 90

# Total seconds of downloading allowed in quick mode; after that only cached data is used
QUICK_BUDGET_SECONDS = 0 if OFFLINE_MODE else 60 * 60

# When the quick run started (to measure the budget)
_quick_started = time.time()

# The careful downloader of build_routes (retries, long waits) - used when not in quick mode
_careful_overpass = br.overpass

# --new-only: download only for roads that are not in the game yet (the roads already in
# india_network.json keep using what is cached), so a busy server's time goes to the new roads first
NEW_ONLY_MODE = "--new-only" in sys.argv

# Seconds to wait between two downloads, so the public server does not refuse us ("too many requests")
DOWNLOAD_PAUSE_SECONDS = 8


def existing_road_ids():
    """Ids of the roads already in the game's network file (empty when there is no file yet)."""
    try:
        with open(OUTPUT_FILE, "r", encoding="utf-8") as f:
            return {road["id"] for road in json.load(f).get("roads", [])}
    except (OSError, ValueError, KeyError) as error:  # no file or a broken one: every road counts as new
        print(f"  note: could not read the old network ({error}), all roads count as new")
        return set()


# Filled once when --new-only is used
_old_roads = existing_road_ids() if NEW_ONLY_MODE else set()


def is_old_road_download(cache_name):
    """True when a download belongs to a road that is already in the game (skipped in --new-only mode)."""
    stem = cache_name.rsplit(".", 1)[0]
    return any(stem.endswith("_" + road) for road in _old_roads)


def quick_overpass(query, cache_name):
    """Like build_routes.overpass, but fast: one try per server and an empty answer on failure."""
    cache_path = os.path.join(br.RAW_DIR, cache_name)
    if os.path.exists(cache_path):
        with open(cache_path, "r", encoding="utf-8") as cached:
            return json.load(cached)
    if is_old_road_download(cache_name):
        return {"elements": []}  # an old road: its cached (or pooled) data is used as before
    if time.time() - _quick_started > QUICK_BUDGET_SECONDS:
        print(f"  skipped {cache_name} (quick-mode time budget used up)")
        return {"elements": []}
    os.makedirs(br.RAW_DIR, exist_ok=True)
    body = urllib.parse.urlencode({"data": query}).encode("utf-8")
    for url in br.OVERPASS_URLS:
        request = urllib.request.Request(url, data=body, headers={"User-Agent": br.USER_AGENT})
        try:
            print(f"  quick download {cache_name} from {url.split('/')[2]}...")
            with urllib.request.urlopen(request, timeout=QUICK_TIMEOUT_SECONDS) as response:
                data = json.loads(response.read().decode("utf-8"))
            with open(cache_path, "w", encoding="utf-8") as out:
                json.dump(data, out, ensure_ascii=False)
            time.sleep(DOWNLOAD_PAUSE_SECONDS)  # be gentle with the free server
            return data
        except Exception as error:  # busy server, timeout, bad answer: try the next server
            print(f"  failed: {error}")
            time.sleep(DOWNLOAD_PAUSE_SECONDS)
    print(f"  gave up on {cache_name} for now (empty answer, not cached)")
    return {"elements": []}


def pooled_cache(prefixes, keep=None):
    """Every element of all cached files whose names start with one of the prefixes (no repeats).
    Used when a road's own download is missing: build_landmarks keeps only what lies near the road,
    so famous places downloaded for other, overlapping roads still land on the right road."""
    pool, seen = [], set()
    try:
        names = sorted(os.listdir(br.RAW_DIR))
    except OSError:  # no cache folder yet: nothing to pool
        return pool
    for name in names:
        if not name.startswith(prefixes):
            continue
        try:
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                elements = json.load(f).get("elements", [])
        except (OSError, ValueError) as error:  # a damaged file: skip it, the others still help
            print(f"  note: skipped damaged cache file {name} ({error})")
            continue
        for element in elements:
            key = (element.get("type"), element.get("id"))
            if key in seen or (keep and not keep(element)):
                continue
            seen.add(key)
            if "lat" not in element and "center" in element:
                element["lat"], element["lon"] = element["center"]["lat"], element["center"]["lon"]
            pool.append(element)
    return pool


def with_pool_fallback(download, prefixes, keep=None):
    """Wraps a download: when it comes back empty (quick mode gave up), use the pooled cache instead."""
    def wrapped(route_id, line_latlon):
        elements = download(route_id, line_latlon)
        if not elements:
            elements = pooled_cache(prefixes, keep)
            print(f"  {route_id}: using {len(elements)} cached elements from nearby roads ({prefixes[0]}...)")
        return elements
    return wrapped


def is_not_village(element):
    """True for temples and city areas (the non-village part of the combined downloads)."""
    return element.get("tags", {}).get("place") != "village"


if QUICK_MODE:
    br.overpass = quick_overpass
    br.download_landmarks = with_pool_fallback(br.download_landmarks, ("landmarks_",))
    br.download_rivers = with_pool_fallback(br.download_rivers, ("rivers_",))
    br.download_nearby_places = with_pool_fallback(br.download_nearby_places, ("nearby_", "near_"), is_not_village)


# Well-known towns and their states, spread over every state the network crosses (thicker near
# state borders). Used only when the OpenStreetMap state lookup could not be downloaded: a town
# without a state takes the state of the closest of these (or of an earlier real lookup).
# (state, [(lat, lon), ...])
REFERENCE_TOWNS = [
    ("Gujarat", [(20.37, 72.90), (20.61, 72.93), (20.95, 72.92), (21.17, 72.83), (21.70, 72.98), (22.31, 73.18),
                 (22.78, 73.61), (22.83, 74.25), (24.17, 72.43), (23.60, 72.97), (23.02, 72.57), (20.47, 72.92)]),
    ("Maharashtra", [(19.97, 72.73), (19.70, 72.77), (20.00, 73.79), (20.90, 74.77), (21.00, 75.56), (20.93, 77.75),
                     (20.70, 77.00), (19.95, 79.30), (17.66, 75.91), (16.70, 74.24), (19.88, 75.34), (19.15, 77.30), (21.35, 74.88), (21.50, 75.00),
                     (17.84, 76.62), (16.22, 74.35), (17.79, 76.33),
                     (18.40, 76.56), (18.52, 73.86), (19.08, 72.88), (21.15, 79.08), (21.21, 72.98), (20.15, 72.80)]),
    ("Haryana", [(28.46, 77.03), (28.41, 77.32), (28.19, 76.62), (28.14, 77.33), (28.99, 77.02), (29.39, 76.97),
                 (28.89, 76.61), (28.36, 76.94), (28.25, 76.55)]),
    ("Delhi", [(28.61, 77.21), (28.70, 77.10), (28.55, 77.25)]),
    ("Rajasthan", [(28.21, 76.86), (27.89, 76.28), (27.99, 76.43), (27.55, 76.60), (27.22, 77.49), (26.70, 77.89),
                   (27.70, 76.20), (26.45, 74.64), (24.58, 73.71), (25.35, 74.63), (24.88, 74.62), (25.18, 75.83),
                   (23.84, 73.71), (24.48, 72.78), (24.89, 72.86), (26.91, 75.79), (27.10, 76.30)]),
    ("Uttar Pradesh", [(27.49, 77.67), (27.18, 78.01), (28.57, 77.32), (28.67, 77.44), (25.45, 78.57), (24.69, 78.41),
                       (26.45, 80.33), (25.44, 81.85), (25.32, 82.97), (25.26, 83.27), (26.85, 80.95), (27.88, 78.08),
                       (26.78, 79.02), (25.75, 82.68), (25.72, 79.15), (25.99, 79.45), (26.93, 77.95), (27.00, 77.96), (24.45, 78.49)]),
    ("Madhya Pradesh", [(26.22, 78.18), (26.50, 78.00), (25.67, 78.46), (23.84, 78.74), (22.72, 75.86), (22.97, 76.05),
                        (23.18, 75.78), (22.77, 74.59), (21.90, 77.90), (22.06, 78.94), (22.08, 79.54), (21.80, 80.18),
                        (21.31, 76.23), (21.83, 76.35), (21.68, 75.09), (21.60, 78.52), (23.26, 77.41), (24.57, 77.73),
                        (24.18, 78.20), (24.03, 78.33), (23.85, 77.94)]),
    ("Bihar", [(24.95, 84.03), (24.79, 85.00), (24.75, 84.37), (25.17, 83.62), (25.59, 85.14)]),
    ("Jharkhand", [(23.80, 86.43), (24.30, 85.42), (23.99, 85.36), (23.34, 85.31), (24.48, 85.88)]),
    ("West Bengal", [(23.68, 86.98), (23.55, 87.32), (23.23, 87.86), (22.33, 87.32), (22.57, 88.36), (22.20, 87.75)]),
    ("Odisha", [(21.49, 86.93), (21.05, 86.50), (20.46, 85.88), (20.30, 85.82), (19.31, 84.79), (21.47, 83.97),
                (21.86, 87.00), (21.20, 83.40), (18.86, 82.57), (18.81, 82.71), (19.05, 82.55), (18.50, 82.80)]),
    ("Andhra Pradesh", [(18.30, 83.90), (17.69, 83.22), (17.00, 81.80), (16.71, 81.10), (16.51, 80.65), (15.50, 80.05),
                        (14.44, 79.99), (15.83, 78.04), (14.68, 77.60), (13.22, 79.10), (18.80, 84.40), (13.63, 79.42), (13.70, 80.02), (13.95, 79.95), (19.11, 84.69), (16.89, 80.10), (16.77, 80.29),
                        (16.67, 80.42)]),
    ("Telangana", [(19.67, 78.53), (19.10, 78.34), (18.32, 78.34), (17.39, 78.49), (16.74, 78.00), (17.14, 79.62),
                   (16.99, 79.97), (17.68, 77.61), (18.68, 79.00), (16.30, 77.80)]),
    ("Karnataka", [(17.91, 77.52), (17.33, 76.83), (15.85, 74.50), (15.36, 75.12), (14.46, 75.92), (14.23, 76.40), (16.40, 74.38), (16.27, 74.48), (16.06, 74.42), (17.80, 76.95),
                   (13.34, 77.10), (12.97, 77.59), (13.14, 78.13), (12.99, 78.18)]),
    ("Tamil Nadu", [(12.74, 77.83), (12.52, 78.21), (12.92, 79.13), (13.08, 80.27), (13.41, 80.11), (12.83, 79.70)]),
    ("Chhattisgarh", [(21.25, 81.63), (21.19, 81.28), (21.10, 81.03), (21.10, 82.10), (21.33, 83.00), (19.07, 82.03),
                      (20.70, 81.55), (20.27, 81.49)]),
    # States added for the all-India network (used only when the state lookup could not be downloaded)
    ("Chandigarh", [(30.73, 76.78), (30.70, 76.80)]),
    ("Punjab", [(31.63, 74.87), (30.90, 75.86), (31.33, 75.58), (31.22, 75.77), (32.04, 75.41), (32.27, 75.65),
                (30.75, 76.65), (30.97, 76.53), (31.18, 76.57), (30.84, 76.19), (30.64, 76.82), (31.82, 75.20)]),
    ("Jammu and Kashmir", [(32.73, 74.86), (32.37, 75.52), (32.56, 75.12), (32.92, 75.14), (33.24, 75.19), (33.73, 75.15),
                           (34.08, 74.80), (34.30, 75.29), (34.23, 74.78)]),
    ("Ladakh", [(34.43, 75.76), (34.56, 76.13), (34.28, 76.78), (34.15, 77.58), (33.83, 77.82), (33.30, 77.75)]),
    ("Himachal Pradesh", [(32.24, 77.19), (31.96, 77.11), (31.71, 76.93), (31.34, 76.76), (32.57, 77.03), (32.90, 77.57),
                          (30.56, 77.30), (30.44, 77.62), (30.51, 77.21)]),
    ("Uttarakhand", [(30.32, 78.03), (29.95, 78.16), (29.85, 77.89), (30.18, 78.12)]),
    ("Haryana", [(29.39, 76.97), (29.69, 76.99), (29.97, 76.88), (30.38, 76.78), (30.69, 76.86), (28.99, 77.02)]),
    ("Bihar", [(25.59, 85.14), (25.56, 84.66), (25.56, 83.98), (25.20, 85.52), (24.89, 85.54), (25.42, 86.13),
               (25.50, 86.48), (25.78, 87.48), (26.11, 87.95), (25.39, 85.92)]),
    ("Jharkhand", [(24.47, 85.59), (23.63, 85.52), (23.18, 85.59), (22.96, 86.05), (22.81, 86.20), (22.27, 86.73)]),
    ("West Bengal", [(26.73, 88.40), (27.04, 88.27), (26.88, 88.28), (26.89, 88.48), (25.00, 88.14), (25.62, 88.12),
                     (24.10, 88.25), (23.41, 88.49), (26.27, 88.19), (26.59, 89.01), (26.52, 89.21), (22.43, 87.87)]),
    ("Sikkim", [(27.34, 88.61), (27.23, 88.50), (27.18, 88.53), (27.17, 88.36), (27.11, 88.32), (27.29, 88.59)]),
    ("Assam", [(26.14, 91.74), (26.48, 90.56), (26.44, 91.44), (24.83, 92.78), (24.87, 92.36), (26.35, 92.68),
               (26.63, 92.80), (26.88, 93.62), (27.24, 94.11), (27.48, 94.91), (26.76, 94.20), (26.52, 93.96),
               (26.02, 93.77), (26.12, 92.20), (24.87, 92.60), (24.81, 93.11)]),
    ("Meghalaya", [(25.58, 91.89), (25.90, 91.88), (25.45, 92.20), (25.36, 92.37), (25.66, 91.90)]),
    ("Mizoram", [(23.73, 92.72), (24.22, 92.68), (24.50, 92.76), (23.93, 92.48)]),
    ("Tripura", [(23.83, 91.29), (24.37, 92.17), (24.16, 91.83), (23.93, 91.86), (23.84, 91.62), (24.20, 92.03)]),
    ("Manipur", [(24.82, 93.94), (24.77, 93.43), (24.85, 93.62), (25.14, 93.97), (25.27, 94.02), (25.51, 94.13)]),
    ("Nagaland", [(25.67, 94.11), (25.91, 93.73), (25.80, 93.78)]),
    ("Arunachal Pradesh", [(27.08, 93.61), (27.10, 93.70)]),
    ("Goa", [(15.49, 73.83), (15.59, 73.81), (15.28, 73.96), (15.01, 74.05)]),
    ("Karnataka", [(12.91, 74.86), (14.81, 74.13), (14.43, 74.42), (13.99, 74.56), (13.34, 74.75), (12.42, 75.74),
                   (12.30, 76.64), (12.52, 76.90), (12.76, 75.20)]),
    ("Kerala", [(9.93, 76.27), (8.52, 76.94), (12.50, 74.99), (11.87, 75.37), (11.26, 75.78), (10.59, 76.04),
                (9.50, 76.34), (8.89, 76.61), (8.40, 77.09), (10.23, 76.20)]),
    ("Tamil Nadu", [(9.93, 78.12), (8.18, 77.43), (8.08, 77.54), (8.71, 77.76), (9.17, 77.87), (10.81, 78.69),
                    (10.79, 79.14), (10.96, 79.39), (11.40, 79.69), (11.75, 79.77), (12.63, 80.19), (12.19, 79.95), (8.31, 77.22)]),
    ("Puducherry", [(11.93, 79.83)]),
    ("Dadra and Nagar Haveli and Daman and Diu", [(20.41, 72.83)]),
]


def cached_real_states():
    """{town node id: state} from every saved OpenStreetMap state lookup (raw/states_*.json)."""
    found = {}
    try:
        names = [n for n in os.listdir(br.RAW_DIR) if n.startswith("states_")]
    except OSError:  # no cache folder: nothing saved yet
        return found
    for name in names:
        try:
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                elements = json.load(f).get("elements", [])
        except (OSError, ValueError) as error:  # a damaged file: skip it
            print(f"  note: skipped damaged state file {name} ({error})")
            continue
        for element in elements:
            tags = element.get("tags", {})
            state = tags.get("state") or tags.get("state_local") or ""
            if state and "<" not in state and tags.get("node_id"):
                found[int(tags["node_id"])] = state
    return found


def known_town_states(cities):
    """(lat, lon, state) of every town whose state is already known: from earlier state downloads and the cities."""
    known = [(city["lat"], city["lon"], city["state"]) for city in cities.values()]
    known += [(lat, lon, state) for state, points in REFERENCE_TOWNS for lat, lon in points]
    try:
        with open(os.path.join(br.RAW_DIR, "places.json"), "r", encoding="utf-8") as f:
            positions = {e["id"]: (e["lat"], e["lon"]) for e in json.load(f)["elements"]}
        for name in os.listdir(br.RAW_DIR):
            if not name.startswith("states_"):
                continue
            with open(os.path.join(br.RAW_DIR, name), "r", encoding="utf-8") as f:
                for element in json.load(f).get("elements", []):
                    tags = element.get("tags", {})
                    state = tags.get("state") or ""
                    node_id = int(tags.get("node_id", 0))
                    if state and "<" not in state and node_id in positions:
                        known.append((*positions[node_id], state))
    except (OSError, ValueError, KeyError) as error:  # a damaged cache file: the cities alone still work
        print(f"  note: could not read old state data ({error})")
    return known


def nearest_state(lat, lon, known):
    """The state of the closest town with a known state (a good guess away from state borders)."""
    best = min(known, key=lambda k: (k[0] - lat) ** 2 + ((k[1] - lon) * math.cos(math.radians(lat))) ** 2)
    return best[2]


# ---------------------------------------------------------------------------
# Building
# ---------------------------------------------------------------------------

# Towns that are kept although the highway only touches their state for a moment (a union territory
# that is a single town just off the highway, so the player still gets to see it)
KEEP_ACROSS_BORDER = {"Daman"}


def road_id(from_id, to_id):
    """A road's id, e.g. "nagpur-jhansi" (also the name of its download files)."""
    return f"{from_id}-{to_id}"


def check_network(cities):
    """Makes sure every road joins two known cities and every city has at least two roads (no dead ends)."""
    roads_per_city = {city_id: 0 for city_id in cities}
    for from_id, to_id, *_ in ROADS:
        if from_id not in cities or to_id not in cities:
            sys.exit(f"Road {from_id} -> {to_id} uses an unknown city id.")
        roads_per_city[from_id] += 1
        roads_per_city[to_id] += 1
    dead_ends = [city_id for city_id, count in roads_per_city.items() if count < 2]
    if dead_ends:
        sys.exit(f"These cities have fewer than two roads (a run would get stuck): {dead_ends}")


def main():
    cities = {c[0]: {"id": c[0], "name": c[1], "nameHi": c[2], "state": c[3], "lat": c[4], "lon": c[5],
                     "start": c[6]} for c in CITIES}
    check_network(cities)

    print("1/4 Reading the towns of India...")
    places = br.download_places()

    print("2/4 Picking the towns along each road...")
    built = {}
    for from_id, to_id, highway, road_km, waypoints in ROADS:
        start, end = cities[from_id], cities[to_id]
        route = {
            "id": road_id(from_id, to_id), "highway": highway, "roadKm": road_km,
            "start": (start["name"], start["lat"], start["lon"]),
            # The destination city is the last waypoint, so the road ends exactly there
            "waypoints": waypoints + [(end["name"], end["lat"], end["lon"])],
        }
        towns, line, line_latlon, road_factor = br.build_route(route, places, REF_LAT)
        built[route["id"]] = (route, towns, line, line_latlon, road_factor)

    print("3/4 Looking up the state of each town...")
    # (id 0 marks a destination that is not an OpenStreetMap town: it has no state to look up)
    all_ids = {town["id"] for (_, towns, *_rest) in built.values() for town in towns if town["id"] > 0}
    # Every real state lookup saved by earlier runs counts (matched by OpenStreetMap id), so a
    # change in the number of towns never throws away real answers
    states = dict(cached_real_states())
    # Only the towns never looked up before are sent to OpenStreetMap (a small, quick question)
    missing_ids = {node_id for node_id in all_ids if node_id not in states}
    if missing_ids:
        states.update(br.download_states(missing_ids))
    # Towns still without a state take the state of the nearest known town
    known = known_town_states(cities)
    for (_, towns, *_rest) in built.values():
        for town in towns:
            if town["id"] not in states:
                states[town["id"]] = nearest_state(town["lat"], town["lon"], known)

    print("4/4 Finding famous places along each road...")
    city_names = {city["name"] for city in cities.values()}
    roads = []
    for from_id, to_id, *_ in ROADS:
        route, towns, line, line_latlon, road_factor = built[road_id(from_id, to_id)]
        end = cities[to_id]
        town_names = {town["name"] for town in towns} | city_names
        landmarks = br.build_landmarks(route, line, line_latlon, road_factor, REF_LAT, town_names)

        town_list = [
            {"name": t["name"], "nameHi": t["nameHi"], "state": states.get(t["id"], ""),
             "km": t["km"], "isCity": t["isCity"], "lat": round(t["lat"], 4), "lon": round(t["lon"], 4)}
            for t in towns
        ]
        # The road must end at its city, with the city's own name and state (the junction)
        if town_list and town_list[-1]["name"] != end["name"]:
            if town_list[-1]["km"] >= route["roadKm"] - br.MIN_SPACING_KM:
                town_list.pop()  # a suburb sitting where the city should be
            town_list.append({})
        if not town_list:
            town_list.append({})
        town_list[-1] = {"name": end["name"], "nameHi": end["nameHi"], "state": end["state"],
                         "km": route["roadKm"], "isCity": True, "lat": end["lat"], "lon": end["lon"]}
        # Other network cities inside the list (passing through) keep their names; drop repeated names
        # (OpenStreetMap sometimes has a second node with a town's name, e.g. a district centre point)
        seen_names = set()
        unique_towns = []
        for town in town_list:
            if town["name"] not in seen_names:
                unique_towns.append(town)
                seen_names.add(town["name"])
        town_list = unique_towns
        # A lone town just off the highway across a state border (towns before and after it are in the
        # same other state) would make the boards say "Welcome A ... Welcome B ... Welcome A" although
        # the highway never crosses back: leave such a town out (never the road's end city)
        town_list = [town for i, town in enumerate(town_list)
                     if town["name"] in KEEP_ACROSS_BORDER
                     or not (0 < i < len(town_list) - 1
                             and town_list[i - 1]["state"] == town_list[i + 1]["state"] != town["state"])]
        roads.append({
            "id": route["id"], "from": from_id, "to": to_id, "highway": route["highway"],
            "totalKm": route["roadKm"], "towns": town_list, "landmarks": landmarks,
        })
        print(f"  {route['id']}: {len(town_list)} towns, {len(landmarks)} famous places")

    output = {
        "source": "(c) OpenStreetMap contributors",
        "license": "Open Database License (ODbL)",
        "note": "Each road is stored from 'from' to 'to'; town and landmark km are road km from the 'from' city.",
        "cities": list(cities.values()),
        "roads": roads,
    }
    os.makedirs(os.path.dirname(OUTPUT_FILE), exist_ok=True)
    with open(OUTPUT_FILE, "w", encoding="utf-8") as out:
        json.dump(output, out, ensure_ascii=False, indent=1)
    print(f"Saved {OUTPUT_FILE} ({os.path.getsize(OUTPUT_FILE) // 1024} KB, "
          f"{len(cities)} cities, {len(roads)} roads)")


if __name__ == "__main__":
    main()
