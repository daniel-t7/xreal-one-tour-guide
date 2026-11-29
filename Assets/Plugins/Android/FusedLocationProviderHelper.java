package com.glassguide.location;

import android.Manifest;
import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.location.Location;
import android.location.LocationManager;
import android.net.Uri;
import android.os.Looper;
import android.provider.Settings;
import android.util.Log;

import com.google.android.gms.location.FusedLocationProviderClient;
import com.google.android.gms.location.LocationCallback;
import com.google.android.gms.location.LocationRequest;
import com.google.android.gms.location.LocationResult;
import com.google.android.gms.location.LocationServices;
import com.google.android.gms.location.Priority;

/**
 * Fused location helper used by GlassGuide. Kept permanently in
 * Assets/Plugins/Android. The Google Play Services dependency is declared in
 * Assets/Plugins/Android/mainTemplate.gradle, never in Library/.
 */
public class FusedLocationProviderHelper {
    private static final String TAG = "GlassGuideFused";

    private final Activity activity;
    private final FusedLocationProviderClient client;
    private final LocationCallback locationCallback;
    private Location cachedLocation;
    private String lastError = "";

    public FusedLocationProviderHelper(Activity activity) {
        this.activity = activity;
        this.client = LocationServices.getFusedLocationProviderClient(activity);
        this.locationCallback = new LocationCallback() {
            @Override
            public void onLocationResult(LocationResult locationResult) {
                if (locationResult == null) {
                    return;
                }
                Location location = locationResult.getLastLocation();
                if (location != null) {
                    cachedLocation = location;
                    lastError = "";
                    Log.d(TAG, "Fused update: " + location.getLatitude() + "," + location.getLongitude()
                            + " accuracy=" + location.getAccuracy() + " provider=" + location.getProvider());
                }
            }
        };
        readLastKnown();
    }

    private boolean hasFinePermission() {
        return activity.checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION)
                == PackageManager.PERMISSION_GRANTED;
    }

    private boolean hasCoarsePermission() {
        return activity.checkSelfPermission(Manifest.permission.ACCESS_COARSE_LOCATION)
                == PackageManager.PERMISSION_GRANTED;
    }

    public boolean hasPermission() {
        return hasFinePermission() || hasCoarsePermission();
    }

    public boolean isLocationEnabled() {
        try {
            LocationManager manager = (LocationManager) activity.getSystemService(Context.LOCATION_SERVICE);
            return manager != null && (manager.isProviderEnabled(LocationManager.GPS_PROVIDER)
                    || manager.isProviderEnabled(LocationManager.NETWORK_PROVIDER));
        } catch (Exception exception) {
            lastError = "Location services check failed: " + exception.getMessage();
            return false;
        }
    }

    public void readLastKnown() {
        if (!hasPermission()) {
            lastError = "Location permission not granted";
            return;
        }
        if (!isLocationEnabled()) {
            lastError = "Location services are off";
            return;
        }

        try {
            client.getLastLocation()
                    .addOnSuccessListener(location -> {
                        if (location != null) {
                            cachedLocation = location;
                            lastError = "";
                        }
                    })
                    .addOnFailureListener(exception -> {
                        lastError = "Last location failed: " + exception.getMessage();
                        Log.w(TAG, lastError);
                    });
        } catch (SecurityException exception) {
            lastError = "Location permission not granted: " + exception.getMessage();
        }
    }

    public void requestLocation() {
        if (!hasPermission()) {
            lastError = "Location permission not granted";
            return;
        }
        if (!isLocationEnabled()) {
            lastError = "Location services are off";
            return;
        }

        try {
            LocationRequest request = new LocationRequest.Builder(
                    Priority.PRIORITY_BALANCED_POWER_ACCURACY, 5000L)
                    .setMinUpdateIntervalMillis(1000L)
                    .setWaitForAccurateLocation(false)
                    .build();
            client.requestLocationUpdates(request, locationCallback, Looper.getMainLooper());
            lastError = "";
        } catch (SecurityException exception) {
            lastError = "Location permission not granted: " + exception.getMessage();
        } catch (Exception exception) {
            lastError = "Fused request failed: " + exception.getMessage();
            Log.w(TAG, lastError);
        }
    }

    public void removeLocationUpdates() {
        try {
            client.removeLocationUpdates(locationCallback);
        } catch (Exception exception) {
            Log.w(TAG, "removeLocationUpdates failed: " + exception.getMessage());
        }
    }

    public boolean hasCachedLocation() {
        return cachedLocation != null;
    }

    public double getLatitude() {
        return cachedLocation != null ? cachedLocation.getLatitude() : 0.0;
    }

    public double getLongitude() {
        return cachedLocation != null ? cachedLocation.getLongitude() : 0.0;
    }

    public float getAccuracy() {
        return cachedLocation != null ? cachedLocation.getAccuracy() : -1f;
    }

    public String getProvider() {
        return cachedLocation != null && cachedLocation.getProvider() != null
                ? cachedLocation.getProvider()
                : "Fused location";
    }

    public String getLastError() {
        return lastError == null ? "" : lastError;
    }

    public void openAppSettings() {
        try {
            Intent intent = new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS);
            intent.setData(Uri.parse("package:" + activity.getPackageName()));
            activity.startActivity(intent);
        } catch (Exception exception) {
            lastError = "Could not open app settings: " + exception.getMessage();
        }
    }
}
