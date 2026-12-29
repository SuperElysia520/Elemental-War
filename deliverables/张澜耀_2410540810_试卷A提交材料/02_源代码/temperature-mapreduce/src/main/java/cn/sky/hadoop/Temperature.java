package cn.sky.hadoop;

import org.apache.hadoop.io.Writable;

import java.io.DataInput;
import java.io.DataOutput;
import java.io.IOException;

/**
 * Value object emitted by the reducer.
 *
 * All three fields keep the NOAA ISD-Lite scale (tenths of a degree Celsius)
 * so that the MapReduce output can be loaded into Hive and MySQL without
 * losing precision. The presentation layer divides by 10.
 */
public class Temperature implements Writable {
    private double maxTemperature;
    private double minTemperature;
    private double avgTemperature;

    public Temperature() {
    }

    public Temperature(
            double maxTemperature,
            double minTemperature,
            double avgTemperature) {
        this.maxTemperature = maxTemperature;
        this.minTemperature = minTemperature;
        this.avgTemperature = avgTemperature;
    }

    public double getMaxTemperature() {
        return maxTemperature;
    }

    public void setMaxTemperature(double maxTemperature) {
        this.maxTemperature = maxTemperature;
    }

    public double getMinTemperature() {
        return minTemperature;
    }

    public void setMinTemperature(double minTemperature) {
        this.minTemperature = minTemperature;
    }

    public double getAvgTemperature() {
        return avgTemperature;
    }

    public void setAvgTemperature(double avgTemperature) {
        this.avgTemperature = avgTemperature;
    }

    @Override
    public void write(DataOutput dataOutput) throws IOException {
        dataOutput.writeDouble(maxTemperature);
        dataOutput.writeDouble(minTemperature);
        dataOutput.writeDouble(avgTemperature);
    }

    @Override
    public void readFields(DataInput dataInput) throws IOException {
        maxTemperature = dataInput.readDouble();
        minTemperature = dataInput.readDouble();
        avgTemperature = dataInput.readDouble();
    }

    @Override
    public String toString() {
        return maxTemperature + "\t" + minTemperature + "\t" + avgTemperature;
    }
}
